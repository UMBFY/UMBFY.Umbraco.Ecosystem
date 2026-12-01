using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>Keeps the package catalogue in line with the feed without anyone remembering to.</summary>
public sealed class PackageCatalogSyncHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly EcosystemPackageFeedOptions _options;
    private readonly ILogger<PackageCatalogSyncHostedService> _logger;

    public PackageCatalogSyncHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<EcosystemPackageFeedOptions> options,
        ILogger<PackageCatalogSyncHostedService> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            // A platform that cannot reach the feed, or does not want to, should not spend the rest
            // of its life failing on a timer.
            _logger.LogInformation("Package feed sync is disabled.");
            return;
        }

        TimeSpan interval = _options.Interval > TimeSpan.Zero
            ? _options.Interval
            : TimeSpan.FromHours(6);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using IServiceScope scope = _scopeFactory.CreateScope();
                IPackageCatalogSyncService sync = scope.ServiceProvider
                    .GetRequiredService<IPackageCatalogSyncService>();
                PackageCatalogSyncResult result = await sync.SyncAsync(cancellationToken: stoppingToken)
                    .ConfigureAwait(false);

                if (result.PackagesAdded > 0 || result.PackagesUpdated > 0 || result.DraftProductsCreated > 0)
                {
                    _logger.LogInformation(
                        "Package catalogue sync: {Discovered} discovered, {Added} added, {Updated} updated, {Drafts} draft products.",
                        result.Discovered,
                        result.PackagesAdded,
                        result.PackagesUpdated,
                        result.DraftProductsCreated);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // The feed is someone else's service and may be down. The catalogue keeps whatever
                // it already had, so a failure here costs nothing until the next run.
                _logger.LogWarning(ex, "Package catalogue sync failed; keeping the existing catalogue.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
