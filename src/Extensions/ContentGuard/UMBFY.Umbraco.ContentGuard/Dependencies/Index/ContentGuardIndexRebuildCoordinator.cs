using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

public enum ContentGuardIndexRebuildAcceptance
{
    Accepted = 0,
    AlreadyRunning = 1,
}

public sealed class ContentGuardIndexRebuildStatus
{
    public required ContentGuardIndexRebuildAcceptance Acceptance { get; init; }
    public required bool IsRebuilding { get; init; }
    public required bool IsHealthy { get; init; }
    public required int EdgeCount { get; init; }
    public required int SourceCount { get; init; }
    public DateTimeOffset? LastSuccessfulIndexUtc { get; init; }
    public DateTimeOffset? LastRebuildCompletedUtc { get; init; }
    public string? LastErrorSummary { get; init; }
    public required string SchemaVersion { get; init; }
}

public interface IContentGuardIndexRebuildCoordinator
{
    Task<ContentGuardIndexRebuildStatus> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts at most one background rebuild. Returns immediately with accepted/already-running.
    /// </summary>
    Task<ContentGuardIndexRebuildStatus> RequestRebuildAsync(CancellationToken cancellationToken = default);
}

public sealed class ContentGuardIndexRebuildCoordinator : IContentGuardIndexRebuildCoordinator
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDependencyIndex _index;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<ContentGuardIndexRebuildCoordinator> _logger;
    private int _localFlight;

    public ContentGuardIndexRebuildCoordinator(
        IServiceScopeFactory scopeFactory,
        IDependencyIndex index,
        IHostApplicationLifetime lifetime,
        ILogger<ContentGuardIndexRebuildCoordinator> logger)
    {
        _scopeFactory = scopeFactory;
        _index = index;
        _lifetime = lifetime;
        _logger = logger;
    }

    public async Task<ContentGuardIndexRebuildStatus> GetStatusAsync(
        CancellationToken cancellationToken = default)
    {
        var diagnostics = await _index.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
        var inFlight = Volatile.Read(ref _localFlight) != 0 || diagnostics.IsRebuilding;
        return Map(diagnostics, inFlight, ContentGuardIndexRebuildAcceptance.AlreadyRunning);
    }

    public async Task<ContentGuardIndexRebuildStatus> RequestRebuildAsync(
        CancellationToken cancellationToken = default)
    {
        var diagnostics = await _index.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
        if (diagnostics.IsRebuilding || Volatile.Read(ref _localFlight) != 0)
        {
            return Map(diagnostics, isRebuilding: true, ContentGuardIndexRebuildAcceptance.AlreadyRunning);
        }

        if (Interlocked.CompareExchange(ref _localFlight, 1, 0) != 0)
        {
            diagnostics = await _index.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
            return Map(diagnostics, isRebuilding: true, ContentGuardIndexRebuildAcceptance.AlreadyRunning);
        }

        var stopping = _lifetime.ApplicationStopping;
        _ = Task.Run(() => RunRebuildAsync(stopping), CancellationToken.None);

        _logger.LogInformation("Content Guard dependency index rebuild accepted (background)");
        return Map(diagnostics, isRebuilding: true, ContentGuardIndexRebuildAcceptance.Accepted);
    }

    private async Task RunRebuildAsync(CancellationToken cancellationToken)
    {
        var started = DateTimeOffset.UtcNow;
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var index = scope.ServiceProvider.GetRequiredService<IDependencyIndex>();
            var result = await index.RebuildAsync(cancellationToken).ConfigureAwait(false);
            _logger.LogInformation(
                "Content Guard dependency index rebuild finished in {DurationMs}ms. Scanned={Scanned}, Indexed={Indexed}, Failed={Failed}, Edges={Edges}, StaleRemoved={StaleRemoved}",
                (DateTimeOffset.UtcNow - started).TotalMilliseconds,
                result.SourcesScanned,
                result.SourcesIndexed,
                result.SourcesFailed,
                result.EdgesWritten,
                result.StaleSourcesRemoved);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation(
                "Content Guard dependency index rebuild cancelled after {DurationMs}ms",
                (DateTimeOffset.UtcNow - started).TotalMilliseconds);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Content Guard dependency index rebuild failed after {DurationMs}ms",
                (DateTimeOffset.UtcNow - started).TotalMilliseconds);
        }
        finally
        {
            Interlocked.Exchange(ref _localFlight, 0);
        }
    }

    internal static ContentGuardIndexRebuildStatus Map(
        DependencyIndexDiagnostics diagnostics,
        bool isRebuilding,
        ContentGuardIndexRebuildAcceptance acceptance) =>
        new()
        {
            Acceptance = acceptance,
            IsRebuilding = isRebuilding,
            IsHealthy = diagnostics.IsHealthy && !isRebuilding,
            EdgeCount = diagnostics.EdgeCount,
            SourceCount = diagnostics.SourceCount,
            LastSuccessfulIndexUtc = diagnostics.LastSuccessfulIndexUtc,
            LastRebuildCompletedUtc = diagnostics.LastRebuildCompletedUtc,
            LastErrorSummary = ContentGuardIndexErrorSummaries.ToSafeSummary(diagnostics.LastError),
            SchemaVersion = diagnostics.SchemaVersion,
        };
}

public static class ContentGuardIndexErrorSummaries
{
    public static string? ToSafeSummary(string? lastError)
    {
        if (string.IsNullOrWhiteSpace(lastError))
            return null;

        if (lastError.StartsWith(IndexErrorCodes.RebuildIncomplete, StringComparison.Ordinal))
            return "Rebuild completed with some source failures.";

        return lastError switch
        {
            IndexErrorCodes.RebuildCancelled => "Rebuild was cancelled.",
            IndexErrorCodes.RebuildInterrupted => "Rebuild was interrupted. Retry to recover.",
            IndexErrorCodes.RebuildEmptyOnPopulatedSite =>
                "Dependency index rebuild found no sources even though the site has content or media. Rebuild again or check logs.",
            IndexErrorCodes.IndexingFailure => "Indexing failed.",
            _ => "Dependency index reported an error.",
        };
    }
}
