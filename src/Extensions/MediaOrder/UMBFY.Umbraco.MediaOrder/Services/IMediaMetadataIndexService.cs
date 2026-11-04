using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaMetadataIndexService
{
    /// <summary>Indexes (inserts or updates) the metadata row for a media item, computing a content hash when possible.</summary>
    Task IndexMediaAsync(IMedia media, CancellationToken cancellationToken = default);

    /// <summary>Removes the metadata row for a deleted media item.</summary>
    Task RemoveMediaAsync(Guid mediaKey, CancellationToken cancellationToken = default);

    /// <summary>Indexes the item only when it is missing or its update timestamp has advanced. Returns true when (re)indexed.</summary>
    Task<bool> EnsureIndexedAsync(IMedia media, CancellationToken cancellationToken = default);
}
