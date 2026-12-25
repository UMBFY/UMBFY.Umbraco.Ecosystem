using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Ai.Connections;

public interface IAiConnectionAuditService
{
    Task<IReadOnlyList<AiConnectionAuditView>> ListAsync(
        Guid? connectionId,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes audit rows older than <see cref="ContentStudioAiOptions.ConnectionAuditRetentionDays"/>.</summary>
    Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Connection audit read model with lazy retention: expired rows are purged at most hourly when the audit is read, so no
/// background worker is needed for M3.2.2.
/// </summary>
public sealed class AiConnectionAuditService : IAiConnectionAuditService
{
    public const int MaxTake = 200;

    private static readonly TimeSpan PurgeInterval = TimeSpan.FromHours(1);

    private readonly IAiConnectionStore _store;
    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;
    private readonly ILogger<AiConnectionAuditService> _logger;
    private long _lastPurgeTicks;

    public AiConnectionAuditService(
        IAiConnectionStore store,
        IOptionsMonitor<ContentStudioAiOptions> options,
        ILogger<AiConnectionAuditService> logger)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<IReadOnlyList<AiConnectionAuditView>> ListAsync(
        Guid? connectionId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        await PurgeIfDueAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<AiConnectionAuditDto> rows = await _store
            .ListAuditAsync(connectionId, Math.Max(0, skip), Math.Clamp(take, 1, MaxTake), cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(r => new AiConnectionAuditView
        {
            Id = r.Id,
            OccurredUtc = r.OccurredUtc,
            ActorKey = r.ActorKey,
            Action = r.Action,
            ConnectionId = r.ConnectionId,
            ProviderId = r.ProviderId,
            SiteRootKey = r.SiteRootKey,
            Detail = r.Detail,
        }).ToArray();
    }

    public async Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default)
    {
        int days = Math.Max(1, _options.CurrentValue.ConnectionAuditRetentionDays);
        int purged = await _store.PurgeAuditOlderThanAsync(DateTime.UtcNow.AddDays(-days), cancellationToken).ConfigureAwait(false);
        Interlocked.Exchange(ref _lastPurgeTicks, DateTime.UtcNow.Ticks);
        if (purged > 0)
            _logger.LogInformation("Content Studio purged {Count} AI connection audit rows older than {Days} days.", purged, days);
        return purged;
    }

    private async Task PurgeIfDueAsync(CancellationToken cancellationToken)
    {
        long last = Interlocked.Read(ref _lastPurgeTicks);
        if (DateTime.UtcNow.Ticks - last < PurgeInterval.Ticks)
            return;

        try
        {
            await PurgeExpiredAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning("Content Studio could not purge expired AI connection audit rows ({ExceptionType}).", ex.GetType().Name);
        }
    }
}
