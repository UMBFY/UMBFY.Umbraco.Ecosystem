using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Services;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.Collaboration.Notifications;

public sealed class ActivityHistoryNotificationHandler(ActivityHistoryRecorder recorder,
    ICollaborationChangeActorResolver actors, ILogger<ActivityHistoryNotificationHandler> logger) :
    INotificationAsyncHandler<ContentSavedNotification>, INotificationAsyncHandler<ContentPublishedNotification>,
    INotificationAsyncHandler<ContentUnpublishedNotification>, INotificationAsyncHandler<MediaSavedNotification>
{
    public Task HandleAsync(ContentSavedNotification notification, CancellationToken cancellationToken) =>
        Content(notification.SavedEntities, "saved");
    public Task HandleAsync(ContentPublishedNotification notification, CancellationToken cancellationToken) =>
        Content(notification.PublishedEntities, "published");
    public Task HandleAsync(ContentUnpublishedNotification notification, CancellationToken cancellationToken) =>
        Content(notification.UnpublishedEntities, "unpublished");
    public Task HandleAsync(MediaSavedNotification notification, CancellationToken cancellationToken)
    {
        try
        {
            if (Actor() is Guid actor)
                foreach (IMedia media in notification.SavedEntities)
                    if (media.Key != Guid.Empty) recorder.Record(new("media", media.Key), actor, "saved");
        }
        catch (Exception ex) { logger.LogWarning(ex, "Collaboration media activity was omitted."); }
        return Task.CompletedTask;
    }

    private Guid? Actor()
    {
        var actor = actors.ResolveCurrentActor();
        return actor.Kind == CollaborationActorKind.User && Guid.TryParse(actor.ActorKey, out Guid key) ? key : null;
    }

    private Task Content(IEnumerable<IContent> contents, string eventType)
    {
        try
        {
            if (Actor() is Guid actor)
                foreach (IContent content in contents)
                    // Native notifications don't reliably identify the changed variant. Never infer it from all available languages.
                    if (content.Key != Guid.Empty && !content.ContentType.Variations.HasFlag(ContentVariation.Culture))
                        recorder.Record(new("content", content.Key), actor, eventType);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Collaboration content activity was omitted."); }
        return Task.CompletedTask;
    }
}
