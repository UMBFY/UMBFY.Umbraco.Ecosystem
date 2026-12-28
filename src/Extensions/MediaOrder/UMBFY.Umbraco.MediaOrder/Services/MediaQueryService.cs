using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Integration;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public sealed class MediaQueryService : IMediaQueryService
{
    private static readonly MediaQueryResult Empty = new()
    {
        Items = [],
        Total = 0,
        Skip = 0,
        Take = 0,
    };

    private readonly IMediaMetadataStore _metadataStore;
    private readonly IMediaFavoriteStore _favoriteStore;
    private readonly IMediaOrderAuthorizationService _authorization;
    private readonly IContentGuardUsageAdapter _usageAdapter;
    private readonly MediaOrderOptions _options;
    private readonly ILogger<MediaQueryService> _logger;

    public MediaQueryService(
        IMediaMetadataStore metadataStore,
        IMediaFavoriteStore favoriteStore,
        IMediaOrderAuthorizationService authorization,
        IContentGuardUsageAdapter usageAdapter,
        IOptions<MediaOrderOptions> options,
        ILogger<MediaQueryService> logger)
    {
        _metadataStore = metadataStore;
        _favoriteStore = favoriteStore;
        _authorization = authorization;
        _usageAdapter = usageAdapter;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<MediaQueryResult> QueryAsync(
        IUser user,
        MediaQueryRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        int take = Math.Clamp(request.Take <= 0 ? _options.MaxPageSize : request.Take, 1, _options.MaxPageSize);
        int skip = Math.Max(0, request.Skip);

        // Scope in SQL: start nodes, recycle bin and the requested folder. Totals then match what the user can open.
        MediaAccessScope scope = _authorization.GetScope(user);
        if (scope.IsEmpty)
            return WithPaging(Empty, skip, take);

        string? folderPath = null;
        if (request.FolderKey is { } folderKey && folderKey != Guid.Empty)
        {
            folderPath = _authorization.GetPath(folderKey);
            bool folderVisible = folderPath is not null
                && (scope.Contains(folderPath) || scope.StartNodePaths.Any(p => p.StartsWith(folderPath + ",", StringComparison.Ordinal)));
            if (!folderVisible)
                return WithPaging(Empty, skip, take);
        }

        string smartCollection = request.SmartCollection?.Trim() ?? string.Empty;

        // Usage data (potentially unused) requires a Content Guard adapter. Without one we must
        // not guess, so return an empty, authoritative result rather than inventing usage.
        bool unusedRequested = request.PotentiallyUnusedOnly == true
            || string.Equals(smartCollection, MediaSmartCollection.PotentiallyUnused, StringComparison.OrdinalIgnoreCase);

        IReadOnlyCollection<Guid>? restrictToUnused = null;
        if (unusedRequested)
        {
            if (!_options.ContentGuardIntegrationEnabled || !_usageAdapter.IsAvailable)
                return WithPaging(Empty, skip, take);

            restrictToUnused = await ResolveUnusedKeysAsync(scope, folderPath, request, cancellationToken).ConfigureAwait(false);
            if (restrictToUnused.Count == 0)
                return WithPaging(Empty, skip, take);
        }

        bool favoritesOnly = request.FavoritesOnly == true
            || string.Equals(smartCollection, MediaSmartCollection.Favorites, StringComparison.OrdinalIgnoreCase);

        IReadOnlyList<Guid>? favoriteKeys = null;
        if (favoritesOnly || _options.FavoritesEnabled)
        {
            favoriteKeys = await _favoriteStore
                .ListMediaKeysByUserAsync(user.Key, cancellationToken)
                .ConfigureAwait(false);
        }

        MediaMetadataQuery query = BuildQuery(request, scope, folderPath, smartCollection, skip, take, favoritesOnly, favoriteKeys, restrictToUnused);

        (IReadOnlyList<MediaMetadataIndexDto> items, long total) =
            await _metadataStore.QueryAsync(query, cancellationToken).ConfigureAwait(false);

        HashSet<Guid> favoriteSet = favoriteKeys?.ToHashSet() ?? [];
        var resultItems = items
            .Select(i => Map(i, favoriteSet.Contains(i.MediaKey)))
            .ToArray();

        return new MediaQueryResult
        {
            Items = resultItems,
            Total = total,
            Skip = skip,
            Take = take,
        };
    }

    private async Task<IReadOnlyCollection<Guid>> ResolveUnusedKeysAsync(
        MediaAccessScope scope,
        string? folderPath,
        MediaQueryRequest request,
        CancellationToken cancellationToken)
    {
        // Resolve candidate keys from the index (optionally scoped to the folder), then ask the
        // adapter which are unreferenced. This avoids pulling the whole library into memory.
        var candidateQuery = BuildQuery(
            request,
            scope,
            folderPath,
            smartCollection: string.Empty,
            skip: 0,
            take: Math.Max(_options.MaxPageSize, 500),
            favoritesOnly: false,
            favoriteKeys: null,
            restrictToKeys: null);

        (IReadOnlyList<MediaMetadataIndexDto> candidates, _) =
            await _metadataStore.QueryAsync(candidateQuery, cancellationToken).ConfigureAwait(false);

        if (candidates.Count == 0)
            return [];

        return await _usageAdapter
            .GetPotentiallyUnusedAsync(candidates.Select(c => c.MediaKey), cancellationToken)
            .ConfigureAwait(false);
    }

    private MediaMetadataQuery BuildQuery(
        MediaQueryRequest request,
        MediaAccessScope scope,
        string? folderPath,
        string smartCollection,
        int skip,
        int take,
        bool favoritesOnly,
        IReadOnlyList<Guid>? favoriteKeys,
        IReadOnlyCollection<Guid>? restrictToKeys)
    {
        string sortField = MediaOrderSortField.IsAllowed(request.SortField)
            ? request.SortField!
            : _options.DefaultSortField;
        string sortDirection = MediaOrderSortDirection.IsAllowed(request.SortDirection)
            ? request.SortDirection!
            : _options.DefaultSortDirection;

        long? minFileSize = request.MinFileSizeBytes;
        bool missingMetadataOnly = request.MissingMetadataOnly == true;
        bool exactDuplicatesOnly = request.ExactDuplicatesOnly == true;
        bool indexFailedOnly = request.IndexFailedOnly == true;

        // Smart collections layer deterministic filter rules and a default sort; an explicit sort from the editor wins.
        bool explicitSort = MediaOrderSortField.IsAllowed(request.SortField);
        switch (smartCollection)
        {
            case MediaSmartCollection.RecentlyUploaded:
                if (!explicitSort)
                {
                    sortField = MediaOrderSortField.CreateDate;
                    sortDirection = MediaOrderSortDirection.Descending;
                }

                break;
            case MediaSmartCollection.RecentlyModified:
                if (!explicitSort)
                {
                    sortField = MediaOrderSortField.UpdateDate;
                    sortDirection = MediaOrderSortDirection.Descending;
                }

                break;
            case MediaSmartCollection.LargeFiles:
                minFileSize = Math.Max(minFileSize ?? 0, _options.LargeFileThresholdBytes);
                if (!explicitSort)
                {
                    sortField = MediaOrderSortField.FileSize;
                    sortDirection = MediaOrderSortDirection.Descending;
                }

                break;
            case MediaSmartCollection.ExactDuplicates:
                exactDuplicatesOnly = true;
                break;
            case MediaSmartCollection.MissingMetadata:
                missingMetadataOnly = true;
                break;
            case MediaSmartCollection.IndexFailed:
                indexFailedOnly = true;
                break;
        }

        return new MediaMetadataQuery
        {
            Scope = scope,
            DescendantOfPath = request.IncludeDescendants ? folderPath : null,
            ImportOperationKey = request.ImportOperationKey,
            IndexFailedOnly = indexFailedOnly ? true : null,
            ParentKey = request.FolderKey,
            IncludeDescendants = request.IncludeDescendants,
            Search = request.Search,
            SortField = sortField,
            SortDirection = sortDirection,
            Skip = skip,
            Take = take,
            MediaTypeAliases = request.MediaTypeAliases,
            Extensions = request.Extensions,
            MimeTypes = request.MimeTypes,
            MinFileSizeBytes = minFileSize,
            MaxFileSizeBytes = request.MaxFileSizeBytes,
            CreatedAfterUtc = request.CreatedAfterUtc,
            CreatedBeforeUtc = request.CreatedBeforeUtc,
            UpdatedAfterUtc = request.UpdatedAfterUtc,
            UpdatedBeforeUtc = request.UpdatedBeforeUtc,
            MinWidth = request.MinWidth,
            MaxWidth = request.MaxWidth,
            MinHeight = request.MinHeight,
            MaxHeight = request.MaxHeight,
            AspectRatio = (int?)request.AspectRatio,
            AnimatedOnly = request.AnimatedOnly,
            MissingMetadataOnly = missingMetadataOnly ? true : null,
            ExactDuplicatesOnly = exactDuplicatesOnly ? true : null,
            FavoritesOnly = favoritesOnly,
            FavoriteMediaKeys = favoritesOnly ? favoriteKeys : null,
            RestrictToMediaKeys = restrictToKeys?.ToArray(),
        };
    }

    private static MediaQueryResult WithPaging(MediaQueryResult source, int skip, int take) => new()
    {
        Items = source.Items,
        Total = source.Total,
        Skip = skip,
        Take = take,
    };

    private static MediaQueryItem Map(MediaMetadataIndexDto dto, bool isFavorite) => new()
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
        IndexStatus = dto.IndexStatus,
    };
}
