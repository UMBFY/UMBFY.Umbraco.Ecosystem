using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.Collaboration.Notifications;

/// <summary>
/// Removes the discussions of a content or media item that is deleted for good. An item in the recycle bin keeps them,
/// because it can be restored. A failure is logged and never stops or undoes the delete in Umbraco.
/// </summary>
public sealed class DiscussionCleanupNotificationHandler(
    IDiscussionCleanupStore store,
    ILogger<DiscussionCleanupNotificationHandler> logger)
    : INotificationHandler<ContentDeletedNotification>, INotificationHandler<MediaDeletedNotification>
{
    public void Handle(ContentDeletedNotification notification) => Delete("content", notification.DeletedEntities);

    public void Handle(MediaDeletedNotification notification) => Delete("media", notification.DeletedEntities);

    private void Delete(string kind, IEnumerable<IEntity> entities)
    {
        Guid[] keys = [.. entities.Select(entity => entity.Key)];
        try
        {
            store.DeleteResources(kind, keys);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "UMBFY Collaboration could not remove the discussions of deleted {Kind} items {Keys}.", kind, keys);
        }
    }
}
