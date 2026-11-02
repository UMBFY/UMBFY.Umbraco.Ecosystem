using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index.Notifications;

/// <summary>
/// Maintains the dependency index from Umbraco content lifecycle events.
/// <para>
/// Authoritative outbound update event: <see cref="ContentSavedNotification"/> /
/// <see cref="MediaSavedNotification"/>. Published notifications are intentionally ignored
/// for indexing to avoid redundant rescans of the same save→publish sequence; the index
/// represents editable (saved) relationships, not published-only relationships.
/// </para>
/// <para>
/// Source removal: recycle-bin / delete / emptied-bin remove outbound edges for the source.
/// Target removal does NOT delete inbound edges — broken references remain discoverable.
/// </para>
/// <para>
/// Failures are logged and recorded in index diagnostics; they never roll back Umbraco saves.
/// </para>
/// </summary>
public sealed class ContentGuardContentSavedIndexHandler
    : INotificationAsyncHandler<ContentSavedNotification>
{
    private readonly IDependencyIndex _index;
    private readonly ILogger<ContentGuardContentSavedIndexHandler> _logger;

    public ContentGuardContentSavedIndexHandler(
        IDependencyIndex index,
        ILogger<ContentGuardContentSavedIndexHandler> logger)
    {
        _index = index;
        _logger = logger;
    }

    public async Task HandleAsync(ContentSavedNotification notification, CancellationToken cancellationToken)
    {
        foreach (var content in notification.SavedEntities)
            await SafeIndexAsync(content, cancellationToken).ConfigureAwait(false);
    }

    private async Task SafeIndexAsync(IContent content, CancellationToken cancellationToken)
    {
        try
        {
            if (content.Key == Guid.Empty)
                return;

            // Never let index maintenance exceptions interrupt save/publish.
            // One immediate retry covers transient store failures; durable recovery is rebuild/Content Health.
            var result = await _index.IndexSourceAsync(content, cancellationToken).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                _logger.LogWarning(
                    "Content Guard index update failed for content {ContentKey}: {Error}. Retrying once.",
                    content.Key,
                    result.Error);
                result = await _index.IndexSourceAsync(content, cancellationToken).ConfigureAwait(false);
            }

            if (!result.Succeeded)
            {
                _logger.LogWarning(
                    "Content Guard index update failed for content {ContentKey} after retry: {Error}. Recover via Content Health rebuild.",
                    content.Key,
                    result.Error);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Content Guard index handler failed for content {ContentKey}. Save/publish is not cancelled.",
                content.Key);
        }
    }
}

public sealed class ContentGuardMediaSavedIndexHandler
    : INotificationAsyncHandler<MediaSavedNotification>
{
    private readonly IDependencyIndex _index;
    private readonly ILogger<ContentGuardMediaSavedIndexHandler> _logger;

    public ContentGuardMediaSavedIndexHandler(
        IDependencyIndex index,
        ILogger<ContentGuardMediaSavedIndexHandler> logger)
    {
        _index = index;
        _logger = logger;
    }

    public async Task HandleAsync(MediaSavedNotification notification, CancellationToken cancellationToken)
    {
        foreach (var media in notification.SavedEntities)
        {
            try
            {
                if (media.Key == Guid.Empty)
                    continue;

                var result = await _index.IndexSourceAsync(media, cancellationToken).ConfigureAwait(false);
                if (!result.Succeeded)
                {
                    _logger.LogWarning(
                        "Content Guard index update failed for media {MediaKey}: {Error}. Retrying once.",
                        media.Key,
                        result.Error);
                    result = await _index.IndexSourceAsync(media, cancellationToken).ConfigureAwait(false);
                }

                if (!result.Succeeded)
                {
                    _logger.LogWarning(
                        "Content Guard index update failed for media {MediaKey} after retry: {Error}. Recover via Content Health rebuild.",
                        media.Key,
                        result.Error);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Content Guard index handler failed for media {MediaKey}. Save/publish is not cancelled.",
                    media.Key);
            }
        }
    }
}

public sealed class ContentGuardContentMovedToRecycleBinIndexHandler
    : INotificationAsyncHandler<ContentMovedToRecycleBinNotification>
{
    private readonly IDependencyIndex _index;
    private readonly ILogger<ContentGuardContentMovedToRecycleBinIndexHandler> _logger;

    public ContentGuardContentMovedToRecycleBinIndexHandler(
        IDependencyIndex index,
        ILogger<ContentGuardContentMovedToRecycleBinIndexHandler> logger)
    {
        _index = index;
        _logger = logger;
    }

    public async Task HandleAsync(ContentMovedToRecycleBinNotification notification, CancellationToken cancellationToken)
    {
        foreach (var move in notification.MoveInfoCollection)
            await SafeRemoveSourceAsync(move.Entity.Key, cancellationToken).ConfigureAwait(false);
    }

    private async Task SafeRemoveSourceAsync(Guid key, CancellationToken cancellationToken)
    {
        try
        {
            await _index.RemoveSourceAsync(key, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard failed removing recycled source {ContentKey}", key);
        }
    }
}

public sealed class ContentGuardContentDeletedIndexHandler
    : INotificationAsyncHandler<ContentDeletedNotification>
{
    private readonly IDependencyIndex _index;
    private readonly ILogger<ContentGuardContentDeletedIndexHandler> _logger;

    public ContentGuardContentDeletedIndexHandler(
        IDependencyIndex index,
        ILogger<ContentGuardContentDeletedIndexHandler> logger)
    {
        _index = index;
        _logger = logger;
    }

    public async Task HandleAsync(ContentDeletedNotification notification, CancellationToken cancellationToken)
    {
        foreach (var content in notification.DeletedEntities)
        {
            try
            {
                await _index.RemoveSourceAsync(content.Key, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Content Guard failed removing deleted source {ContentKey}", content.Key);
            }
        }
    }
}

public sealed class ContentGuardMediaDeletedIndexHandler
    : INotificationAsyncHandler<MediaDeletedNotification>
{
    private readonly IDependencyIndex _index;
    private readonly ILogger<ContentGuardMediaDeletedIndexHandler> _logger;

    public ContentGuardMediaDeletedIndexHandler(
        IDependencyIndex index,
        ILogger<ContentGuardMediaDeletedIndexHandler> logger)
    {
        _index = index;
        _logger = logger;
    }

    public async Task HandleAsync(MediaDeletedNotification notification, CancellationToken cancellationToken)
    {
        foreach (var media in notification.DeletedEntities)
        {
            try
            {
                // Source outbound edges are removed. Inbound edges that target this media remain
                // so future Content Health can report broken media references.
                await _index.RemoveSourceAsync(media.Key, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Content Guard failed removing deleted media source {MediaKey}", media.Key);
            }
        }
    }
}
