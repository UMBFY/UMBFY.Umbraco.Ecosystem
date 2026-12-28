using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

public sealed class EditReservationCleanupService(IEditReservationStore store, IRuntimeState runtime, TimeProvider clock,
    ILogger<EditReservationCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMinutes(5), clock, stoppingToken).ConfigureAwait(false);
                try
                {
                    // Clean expired leases even when the feature is switched off.
                    if (runtime.Level == RuntimeLevel.Run) store.DeleteExpired(100);
                }
                catch (Exception ex) { logger.LogWarning(ex, "Collaboration reservation cleanup will retry."); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
