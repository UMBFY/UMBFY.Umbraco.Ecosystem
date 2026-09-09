using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Schedules Content Guard index bootstrap once the Umbraco host reaches RuntimeLevel.Run.
/// Fresh installs often fire <c>UmbracoApplicationStarted</c> while still installing; this
/// waits for readiness instead of permanently skipping bootstrap.
/// </summary>
public interface IContentGuardIndexBootstrapScheduler
{
    /// <summary>
    /// Starts a single background attempt (immediate if ready, otherwise wait-then-run).
    /// Additional calls are ignored.
    /// </summary>
    void Schedule();
}

public sealed class ContentGuardIndexBootstrapScheduler : IContentGuardIndexBootstrapScheduler
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<ContentGuardIndexBootstrapScheduler> _logger;
    private int _scheduled;

    public ContentGuardIndexBootstrapScheduler(
        IServiceScopeFactory scopeFactory,
        IHostApplicationLifetime lifetime,
        ILogger<ContentGuardIndexBootstrapScheduler> logger)
    {
        _scopeFactory = scopeFactory;
        _lifetime = lifetime;
        _logger = logger;
    }

    public void Schedule()
    {
        if (Interlocked.Exchange(ref _scheduled, 1) != 0)
            return;

        _ = Task.Run(
            () => RunWhenReadyAsync(_lifetime.ApplicationStopping),
            CancellationToken.None);
    }

    internal async Task RunWhenReadyAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var readiness = scope.ServiceProvider.GetRequiredService<IContentGuardUmbracoHostReadiness>();
                if (readiness.IsReadyForPackageInitialization)
                {
                    var bootstrap = scope.ServiceProvider.GetRequiredService<IContentGuardIndexBootstrap>();
                    await bootstrap.RunAsync(cancellationToken).ConfigureAwait(false);
                    return;
                }

                _logger.LogInformation(
                    "Content Guard initialization waiting for Umbraco RuntimeLevel.Run (current {Level})",
                    readiness.Level);
                await Task.Delay(PollInterval, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Site shutdown before install completed, or bootstrap cancelled.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard index bootstrap failed");
        }
    }
}
