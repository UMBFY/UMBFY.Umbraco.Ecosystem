using UMBFY.Umbraco.MediaOrder.Models;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaBulkOperationService
{
    Task<IReadOnlyList<MediaRenamePreviewItem>> PreviewRenameAsync(
        IUser user,
        MediaRenameRequest request,
        CancellationToken cancellationToken = default);

    Task<MediaBulkOperationResult> ExecuteRenameAsync(
        IUser user,
        MediaRenameRequest request,
        CancellationToken cancellationToken = default);

    Task<MediaBulkOperationResult> AddFavoritesAsync(
        IUser user,
        IReadOnlyList<Guid> mediaKeys,
        CancellationToken cancellationToken = default);

    Task<MediaBulkOperationResult> RemoveFavoritesAsync(
        IUser user,
        IReadOnlyList<Guid> mediaKeys,
        CancellationToken cancellationToken = default);

    Task<MediaBulkOperationResult> MoveAsync(
        IUser user,
        IReadOnlyList<Guid> mediaKeys,
        Guid? targetFolderKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exports indexed metadata for authorized media keys as CSV (no storage paths).
    /// </summary>
    Task<string> ExportMetadataCsvAsync(
        IUser user,
        IReadOnlyList<Guid> mediaKeys,
        CancellationToken cancellationToken = default);
}
