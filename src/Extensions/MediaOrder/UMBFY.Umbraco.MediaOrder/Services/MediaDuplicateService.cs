using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public sealed class MediaDuplicateService : IMediaDuplicateService
{
    // Upper bound on exact-duplicate rows materialized for grouping. Keeps memory bounded on
    // libraries with pathological duplication while remaining generous for real-world sites.
    private const int MaxScannedDuplicates = 5000;

    private static readonly MediaDuplicateReport EmptyReport = new()
    {
        Groups = [],
        TotalGroups = 0,
        Skip = 0,
        Take = 0,
    };

    private readonly IMediaMetadataStore _metadataStore;
    private readonly IMediaFavoriteStore _favoriteStore;
    private readonly IMediaOrderAuthorizationService _authorization;
    private readonly MediaOrderOptions _options;

    public MediaDuplicateService(
        IMediaMetadataStore metadataStore,
        IMediaFavoriteStore favoriteStore,
        IMediaOrderAuthorizationService authorization,
        IOptions<MediaOrderOptions> options)
    {
        _metadataStore = metadataStore;
        _favoriteStore = favoriteStore;
        _authorization = authorization;
        _options = options.Value;
    }

    public async Task<MediaDuplicateReport> GetDuplicatesAsync(
        IUser user,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (!_options.DuplicateDetectionEnabled)
            return WithPaging(EmptyReport, skip, take);

        // Groups are counted and paged in SQL inside the caller's start nodes: a copy the user cannot open never
        // turns a single visible file into a "duplicate".
        MediaAccessScope scope = _authorization.GetScope(user);
        if (scope.IsEmpty)
            return WithPaging(EmptyReport, skip, take);

        take = Math.Clamp(take <= 0 ? _options.MaxPageSize : take, 1, _options.MaxPageSize);
        skip = Math.Max(0, skip);

        long totalGroups = await _metadataStore.CountDuplicateGroupsAsync(scope, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<(string ContentHash, int Count, long TotalBytes)> page = await _metadataStore
            .GetDuplicateGroupsAsync(skip, take, scope, cancellationToken)
            .ConfigureAwait(false);

        if (page.Count == 0)
        {
            return new MediaDuplicateReport { Groups = [], TotalGroups = totalGroups, Skip = skip, Take = take };
        }

        (IReadOnlyList<MediaMetadataIndexDto> rows, _) = await _metadataStore
            .QueryAsync(
                new MediaMetadataQuery
                {
                    Scope = scope,
                    ContentHashes = page.Select(p => p.ContentHash).ToArray(),
                    SortField = MediaOrderSortField.CreateDate,
                    SortDirection = MediaOrderSortDirection.Ascending,
                    Skip = 0,
                    Take = MaxScannedDuplicates,
                },
                cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<Guid> favoriteKeys = _options.FavoritesEnabled
            ? await _favoriteStore.ListMediaKeysByUserAsync(user.Key, cancellationToken).ConfigureAwait(false)
            : [];
        var favoriteSet = favoriteKeys.ToHashSet();

        ILookup<string, MediaMetadataIndexDto> byHash = rows.ToLookup(r => r.ContentHash ?? string.Empty);
        MediaDuplicateGroup[] groups = page
            .Select(p => byHash[p.ContentHash])
            .Where(g => g.Count() > 1)
            .Select(g => BuildGroup(g.GroupBy(r => r.ContentHash!).First(), favoriteSet))
            .ToArray();

        return new MediaDuplicateReport
        {
            Groups = groups,
            TotalGroups = totalGroups,
            Skip = skip,
            Take = take,
        };
    }

    private static MediaDuplicateGroup BuildGroup(
        IGrouping<string, MediaMetadataIndexDto> group,
        IReadOnlySet<Guid> favoriteSet)
    {
        MediaMetadataIndexDto[] members = group
            .OrderBy(r => r.CreateDateUtc)
            .ThenBy(r => r.MediaName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        long totalBytes = members.Sum(m => m.FileSizeBytes ?? 0);
        // Reclaimable = everything except the oldest retained copy.
        long retainedBytes = members.Length > 0 ? members[0].FileSizeBytes ?? 0 : 0;
        long reclaimable = Math.Max(0, totalBytes - retainedBytes);

        return new MediaDuplicateGroup
        {
            ContentHash = group.Key,
            Count = members.Length,
            TotalBytes = totalBytes,
            ReclaimableBytes = reclaimable,
            Items = members.Select(m => Map(m, favoriteSet.Contains(m.MediaKey), members.Length)).ToArray(),
        };
    }

    private static MediaDuplicateReport WithPaging(MediaDuplicateReport source, int skip, int take) => new()
    {
        Groups = source.Groups,
        TotalGroups = source.TotalGroups,
        Skip = Math.Max(0, skip),
        Take = take <= 0 ? 0 : take,
    };

    private static MediaQueryItem Map(MediaMetadataIndexDto dto, bool isFavorite, int duplicateCount) => new()
    {
        MediaKey = dto.MediaKey,
        Name = dto.MediaName,
        MediaTypeAlias = dto.MediaTypeAlias,
        Extension = dto.Extension,
        MimeType = dto.MimeType,
        FileSizeBytes = dto.FileSizeBytes,
        Width = dto.Width,
        Height = dto.Height,
        CreateDateUtc = dto.CreateDateUtc,
        UpdateDateUtc = dto.UpdateDateUtc,
        ParentKey = dto.ParentKey,
        IsFavorite = isFavorite,
        ContentHash = dto.ContentHash,
        DuplicateCount = duplicateCount,
        IndexStatus = dto.IndexStatus,
    };
}
