using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>Runs grace exhaustion and delivers queued billing notification hooks.</summary>
public sealed class DunningBillingHostedService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DunningBillingHostedService> _logger;

    public DunningBillingHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<DunningBillingHostedService> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using IServiceScope scope = _scopeFactory.CreateScope();
                EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
                IDunningService dunning = scope.ServiceProvider.GetRequiredService<IDunningService>();
                IBillingNotificationDeliveryService delivery = scope.ServiceProvider
                    .GetRequiredService<IBillingNotificationDeliveryService>();

                await dunning.ExhaustGraceAsync(DateTimeOffset.UtcNow, stoppingToken).ConfigureAwait(false);
                await db.SaveChangesAsync(stoppingToken).ConfigureAwait(false);
                await delivery.DeliverPendingAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Dunning/billing notification processing failed.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
