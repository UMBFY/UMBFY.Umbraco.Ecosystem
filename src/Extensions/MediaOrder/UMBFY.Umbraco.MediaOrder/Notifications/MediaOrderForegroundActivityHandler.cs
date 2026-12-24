using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.MediaOrder.Notifications;

/// <summary>
/// Marks foreground activity at the start of every content and media change, so the index job stands aside while
/// Umbraco finishes it (see <see cref="MediaOrderForegroundActivity"/>). No database access: it only stamps the time.
/// </summary>
public sealed class MediaOrderForegroundActivityHandler :
    INotificationHandler<ContentSavingNotification>,
    INotificationHandler<ContentPublishingNotification>,
    INotificationHandler<ContentUnpublishingNotification>,
    INotificationHandler<ContentMovingNotification>,
    INotificationHandler<ContentMovingToRecycleBinNotification>,
    INotificationHandler<ContentDeletingNotification>,
    INotificationHandler<MediaSavingNotification>,
    INotificationHandler<MediaMovingNotification>,
    INotificationHandler<MediaMovingToRecycleBinNotification>,
    INotificationHandler<MediaDeletingNotification>
{
    private readonly MediaOrderForegroundActivity _activity;

    public MediaOrderForegroundActivityHandler(MediaOrderForegroundActivity activity) => _activity = activity;

    public void Handle(ContentSavingNotification notification) => _activity.Mark();

    public void Handle(ContentPublishingNotification notification) => _activity.Mark();

    public void Handle(ContentUnpublishingNotification notification) => _activity.Mark();

    public void Handle(ContentMovingNotification notification) => _activity.Mark();

    public void Handle(ContentMovingToRecycleBinNotification notification) => _activity.Mark();

    public void Handle(ContentDeletingNotification notification) => _activity.Mark();

    public void Handle(MediaSavingNotification notification) => _activity.Mark();

    public void Handle(MediaMovingNotification notification) => _activity.Mark();

    public void Handle(MediaMovingToRecycleBinNotification notification) => _activity.Mark();

    public void Handle(MediaDeletingNotification notification) => _activity.Mark();
}
