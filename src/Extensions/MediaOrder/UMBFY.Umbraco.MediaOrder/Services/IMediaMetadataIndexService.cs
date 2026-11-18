using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaMetadataIndexService
{
    /// <summary>
    /// Inserts or updates the metadata row for a media item. Cheap: the content hash is kept when the file is unchanged
    /// and otherwise queued (<c>HashPending</c>) for the background index job, so saves and uploads never wait on it.
    /// </summary>
    Task IndexMediaAsync(IMedia media, CancellationToken cancellationToken = default);

    /// <summary>As <see cref="IndexMediaAsync(IMedia, CancellationToken)"/>, recording the folder import that created the item.</summary>
    Task IndexMediaAsync(IMedia media, Guid? importOperationKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates location after a move or a move to the recycle bin: the item's path and parent, and the paths of every
    /// indexed descendant (by path prefix). Never re-hashes.
    /// </summary>
    Task UpdateLocationAsync(IMedia media, string? originalPath, CancellationToken cancellationToken = default);

    /// <summary>Hashes up to <paramref name="maxItems"/> queued files with bounded concurrency. Returns how many were processed.</summary>
    Task<int> ProcessHashQueueAsync(int maxItems, CancellationToken cancellationToken = default);

    /// <summary>Removes the metadata row for a deleted media item.</summary>
    Task RemoveMediaAsync(Guid mediaKey, CancellationToken cancellationToken = default);

    /// <summary>Indexes the item only when it is missing or its update timestamp has advanced. Returns true when (re)indexed.</summary>
    Task<bool> EnsureIndexedAsync(IMedia media, CancellationToken cancellationToken = default);
}
