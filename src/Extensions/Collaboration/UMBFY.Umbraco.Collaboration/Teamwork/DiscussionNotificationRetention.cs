using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

public interface IDiscussionNotificationRetentionStore
{
    int DeleteExpired(DateTime cutoffUtc, int take);
}

/// <summary>Bounded, non-blocking maintenance of inbox history, independent of editorial records.</summary>
public sealed class DiscussionNotificationRetentionHostedService(IDiscussionNotificationRetentionStore store,
    IRuntimeState runtime, IOptionsMonitor<CollaborationOptions> collaboration,
    DiscussionNotificationRetentionSettings settings, TimeProvider clock,
    ILogger<DiscussionNotificationRetentionHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                int delayMinutes = 5;
                try
                {
                    delayMinutes = Math.Clamp(settings.IntervalMinutes, 1, 1440);
                    if (runtime.Level == RuntimeLevel.Run && collaboration.CurrentValue.Enabled)
                    {
                        DiscussionNotificationRetentionOptions current = settings.Get();
                        if (current.Enabled && current.IsValid)
                        {
                            DateTime cutoff = clock.GetUtcNow().UtcDateTime.AddDays(-current.RetentionDays);
                            // A small batch per tick, even on sites with a large backlog.
                            stoppingToken.ThrowIfCancellationRequested();
                            store.DeleteExpired(cutoff, 100);
                        }
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Collaboration notification expiry failed; it will retry.");
                }

                await Task.Delay(TimeSpan.FromMinutes(delayMinutes), clock, stoppingToken)
                    .ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
