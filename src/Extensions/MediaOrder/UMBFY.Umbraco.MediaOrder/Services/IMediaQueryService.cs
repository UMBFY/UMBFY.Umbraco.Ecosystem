using UMBFY.Umbraco.MediaOrder.Models;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaQueryService
{
    Task<MediaQueryResult> QueryAsync(
        IUser user,
        MediaQueryRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>Well-known smart collection identifiers accepted by <see cref="MediaQueryRequest.SmartCollection"/>.</summary>
public static class MediaSmartCollection
{
    public const string RecentlyUploaded = "recentlyUploaded";
    public const string RecentlyModified = "recentlyModified";
    public const string LargeFiles = "largeFiles";
    public const string Favorites = "favorites";
    public const string ExactDuplicates = "exactDuplicates";
    public const string MissingMetadata = "missingMetadata";
    public const string PotentiallyUnused = "potentiallyUnused";
    public const string IndexFailed = "indexFailed";
}
