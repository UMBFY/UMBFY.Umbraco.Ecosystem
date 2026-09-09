using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index.Notifications;

/// <summary>
/// Schedules index bootstrap after Umbraco has started (and after unattended install).
/// Does not block boot. If the host is still installing, bootstrap waits for RuntimeLevel.Run.
/// </summary>
public sealed class ContentGuardIndexBootstrapHandler
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>,
      INotificationAsyncHandler<UnattendedInstallNotification>
{
    private readonly IContentGuardIndexBootstrapScheduler _scheduler;

    public ContentGuardIndexBootstrapHandler(IContentGuardIndexBootstrapScheduler scheduler)
    {
        _scheduler = scheduler;
    }

    public Task HandleAsync(
        UmbracoApplicationStartedNotification notification,
        CancellationToken cancellationToken)
    {
        _scheduler.Schedule();
        return Task.CompletedTask;
    }

    public Task HandleAsync(
        UnattendedInstallNotification notification,
        CancellationToken cancellationToken)
    {
        _scheduler.Schedule();
        return Task.CompletedTask;
    }
}
