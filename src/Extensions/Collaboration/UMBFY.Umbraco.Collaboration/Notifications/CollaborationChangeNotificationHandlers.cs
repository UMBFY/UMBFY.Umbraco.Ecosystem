using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Resources;
using UMBFY.Umbraco.Collaboration.Services;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.Collaboration.Notifications;

/// <summary>
/// Post-success Umbraco content/media change bridge into Collaboration awareness.
/// Failures are swallowed so Umbraco save/publish is never rolled back.
/// </summary>
public sealed class CollaborationContentSavedNotificationHandler
    : INotificationAsyncHandler<ContentSavedNotification>
{
    private readonly IChangeNotificationService _changes;
    private readonly ICollaborationChangeActorResolver _actors;
    private readonly ILogger<CollaborationContentSavedNotificationHandler> _logger;

    public CollaborationContentSavedNotificationHandler(
        IChangeNotificationService changes,
        ICollaborationChangeActorResolver actors,
        ILogger<CollaborationContentSavedNotificationHandler> logger)
    {
        _changes = changes;
        _actors = actors;
        _logger = logger;
    }

    public async Task HandleAsync(ContentSavedNotification notification, CancellationToken cancellationToken)
    {
        try
        {
            CollaborationChangeActor actor = _actors.ResolveCurrentActor();
            foreach (IContent content in notification.SavedEntities)
            {
                if (content.Key == Guid.Empty)
                {
                    continue;
                }

                CollaborationResource resource = new(CollaborationResourceType.Content, content.Key.ToString("D"));
                await _changes
                    .PublishAsync(
                        resource,
                        CollaborationChangeType.Saved,
                        content.Name,
                        actor,
                        revision: UmbracoCollaborationResourceRevisionResolver.FromUmbracoVersion(content.VersionId, content.UpdateDate),
                        cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UMBFY Collaboration ContentSaved handler failed.");
        }
    }
}

public sealed class CollaborationContentPublishedNotificationHandler
    : INotificationAsyncHandler<ContentPublishedNotification>
{
    private readonly IChangeNotificationService _changes;
    private readonly ICollaborationChangeActorResolver _actors;
    private readonly ILogger<CollaborationContentPublishedNotificationHandler> _logger;

    public CollaborationContentPublishedNotificationHandler(
        IChangeNotificationService changes,
        ICollaborationChangeActorResolver actors,
        ILogger<CollaborationContentPublishedNotificationHandler> logger)
    {
        _changes = changes;
        _actors = actors;
        _logger = logger;
    }

    public async Task HandleAsync(ContentPublishedNotification notification, CancellationToken cancellationToken)
    {
        try
        {
            CollaborationChangeActor actor = _actors.ResolveCurrentActor();
            foreach (IContent content in notification.PublishedEntities)
            {
                if (content.Key == Guid.Empty)
                {
                    continue;
                }

                CollaborationResource resource = new(CollaborationResourceType.Content, content.Key.ToString("D"));
                await _changes
                    .PublishAsync(
                        resource,
                        CollaborationChangeType.Published,
                        content.Name,
                        actor,
                        revision: UmbracoCollaborationResourceRevisionResolver.FromUmbracoVersion(content.VersionId, content.UpdateDate),
                        cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UMBFY Collaboration ContentPublished handler failed.");
        }
    }
}

public sealed class CollaborationMediaSavedNotificationHandler
    : INotificationAsyncHandler<MediaSavedNotification>
{
    private readonly IChangeNotificationService _changes;
    private readonly ICollaborationChangeActorResolver _actors;
    private readonly ILogger<CollaborationMediaSavedNotificationHandler> _logger;

    public CollaborationMediaSavedNotificationHandler(
        IChangeNotificationService changes,
        ICollaborationChangeActorResolver actors,
        ILogger<CollaborationMediaSavedNotificationHandler> logger)
    {
        _changes = changes;
        _actors = actors;
        _logger = logger;
    }

    public async Task HandleAsync(MediaSavedNotification notification, CancellationToken cancellationToken)
    {
        try
        {
            CollaborationChangeActor actor = _actors.ResolveCurrentActor();
            foreach (IMedia media in notification.SavedEntities)
            {
                if (media.Key == Guid.Empty)
                {
                    continue;
                }

                CollaborationResource resource = new(CollaborationResourceType.Media, media.Key.ToString("D"));
                await _changes
                    .PublishAsync(
                        resource,
                        CollaborationChangeType.Saved,
                        media.Name,
                        actor,
                        revision: UmbracoCollaborationResourceRevisionResolver.FromUmbracoVersion(media.VersionId, media.UpdateDate),
                        cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UMBFY Collaboration MediaSaved handler failed.");
        }
    }
}
