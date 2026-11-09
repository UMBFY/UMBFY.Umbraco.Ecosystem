using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.MediaOrder.Notifications;

/// <summary>
/// Keeps the Media Order metadata index in sync with the Umbraco media lifecycle.
/// Index failures are logged and swallowed — they never roll back a media save/move/delete.
/// </summary>
public sealed class MediaOrderMediaSavedNotificationHandler
    : INotificationAsyncHandler<MediaSavedNotification>
{
    private readonly IMediaMetadataIndexService _indexService;
    private readonly ILogger<MediaOrderMediaSavedNotificationHandler> _logger;

    public MediaOrderMediaSavedNotificationHandler(
        IMediaMetadataIndexService indexService,
        ILogger<MediaOrderMediaSavedNotificationHandler> logger)
    {
        _indexService = indexService;
        _logger = logger;
    }

    public async Task HandleAsync(MediaSavedNotification notification, CancellationToken cancellationToken)
    {
        foreach (IMedia media in notification.SavedEntities)
        {
            try
            {
                if (media.Key == Guid.Empty)
                    continue;

                await _indexService.IndexMediaAsync(media, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Media Order index update failed for saved media {MediaKey}", media.Key);
            }
        }
    }
}

public sealed class MediaOrderMediaMovedNotificationHandler
    : INotificationAsyncHandler<MediaMovedNotification>
{
    private readonly IMediaMetadataIndexService _indexService;
    private readonly ILogger<MediaOrderMediaMovedNotificationHandler> _logger;

    public MediaOrderMediaMovedNotificationHandler(
        IMediaMetadataIndexService indexService,
        ILogger<MediaOrderMediaMovedNotificationHandler> logger)
    {
        _indexService = indexService;
        _logger = logger;
    }

    public async Task HandleAsync(MediaMovedNotification notification, CancellationToken cancellationToken)
    {
        foreach (MoveEventInfo<IMedia> move in notification.MoveInfoCollection)
        {
            IMedia media = move.Entity;
            try
            {
                if (media.Key == Guid.Empty)
                    continue;

                // Path, parent and every indexed descendant follow the move; the file is not re-hashed.
                await _indexService.UpdateLocationAsync(media, move.OriginalPath, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Media Order index update failed for moved media {MediaKey}", media.Key);
            }
        }
    }
}

public sealed class MediaOrderMediaDeletedNotificationHandler
    : INotificationAsyncHandler<MediaDeletedNotification>
{
    private readonly IMediaMetadataIndexService _indexService;
    private readonly IMediaFavoriteStore _favoriteStore;
    private readonly ILogger<MediaOrderMediaDeletedNotificationHandler> _logger;

    public MediaOrderMediaDeletedNotificationHandler(
        IMediaMetadataIndexService indexService,
        IMediaFavoriteStore favoriteStore,
        ILogger<MediaOrderMediaDeletedNotificationHandler> logger)
    {
        _indexService = indexService;
        _favoriteStore = favoriteStore;
        _logger = logger;
    }

    public async Task HandleAsync(MediaDeletedNotification notification, CancellationToken cancellationToken)
    {
        foreach (IMedia media in notification.DeletedEntities)
        {
            try
            {
                if (media.Key == Guid.Empty)
                    continue;

                await _indexService.RemoveMediaAsync(media.Key, cancellationToken).ConfigureAwait(false);
                await _favoriteStore.DeleteByMediaKeyAsync(media.Key, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Media Order index cleanup failed for deleted media {MediaKey}", media.Key);
            }
        }
    }
}

/// <summary>
/// Trashed media keep their index row (restore brings them back) but their path moves under the recycle bin, which
/// every query and figure excludes.
/// </summary>
public sealed class MediaOrderMediaMovedToRecycleBinNotificationHandler
    : INotificationAsyncHandler<MediaMovedToRecycleBinNotification>
{
    private readonly IMediaMetadataIndexService _indexService;
    private readonly ILogger<MediaOrderMediaMovedToRecycleBinNotificationHandler> _logger;

    public MediaOrderMediaMovedToRecycleBinNotificationHandler(
        IMediaMetadataIndexService indexService,
        ILogger<MediaOrderMediaMovedToRecycleBinNotificationHandler> logger)
    {
        _indexService = indexService;
        _logger = logger;
    }

    public async Task HandleAsync(MediaMovedToRecycleBinNotification notification, CancellationToken cancellationToken)
    {
        foreach (MoveToRecycleBinEventInfo<IMedia> move in notification.MoveInfoCollection)
        {
            IMedia media = move.Entity;
            try
            {
                if (media.Key == Guid.Empty)
                    continue;

                await _indexService.UpdateLocationAsync(media, move.OriginalPath, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Media Order index update failed for trashed media {MediaKey}", media.Key);
            }
        }
    }
}
