using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public sealed class MediaInsightsService : IMediaInsightsService
{
    private const int LargestFilesTake = 10;
    private const int ExportHardCap = 1000;

    private readonly IMediaMetadataStore _metadataStore;
    private readonly IMediaOrderAuthorizationService _authorization;
    private readonly MediaOrderOptions _options;

    public MediaInsightsService(
        IMediaMetadataStore metadataStore,
        IMediaOrderAuthorizationService authorization,
        IOptions<MediaOrderOptions> options)
    {
        _metadataStore = metadataStore;
        _authorization = authorization;
        _options = options.Value;
    }

    public async Task<MediaInsights> GetInsightsAsync(IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (!_options.InsightsEnabled
            || !await _authorization.CanAccessRootAsync(user, cancellationToken).ConfigureAwait(false))
        {
            return Empty();
        }

        long total = await _metadataStore.CountAsync(cancellationToken).ConfigureAwait(false);
        long totalBytes = await _metadataStore.SumFileSizeAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<string, int> byType =
            await _metadataStore.CountByMediaTypeAsync(cancellationToken).ConfigureAwait(false);
        long largeFiles = await _metadataStore
            .CountLargeFilesAsync(_options.LargeFileThresholdBytes, cancellationToken)
            .ConfigureAwait(false);
        long missing = await _metadataStore.CountMissingMetadataAsync(cancellationToken).ConfigureAwait(false);
        long duplicateGroups = _options.DuplicateDetectionEnabled
            ? await _metadataStore.CountDuplicateGroupsAsync(cancellationToken).ConfigureAwait(false)
            : 0;

        IReadOnlyList<MediaInsightFileItem> largest = await LoadLargestFilesAsync(user, cancellationToken)
            .ConfigureAwait(false);

        return new MediaInsights
        {
            TotalItems = total,
            TotalBytes = totalBytes,
            CountByMediaType = byType,
            LargeFileCount = largeFiles,
            MissingMetadataCount = missing,
            DuplicateGroupCount = duplicateGroups,
            LargeFileThresholdBytes = _options.LargeFileThresholdBytes,
            DuplicateDetectionEnabled = _options.DuplicateDetectionEnabled,
            LargestFiles = largest,
        };
    }

    public async Task<string> ExportIndexCsvAsync(
        IUser user,
        int skip = 0,
        int take = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        if (!_options.InsightsEnabled
            || !await _authorization.CanAccessRootAsync(user, cancellationToken).ConfigureAwait(false))
        {
            return MediaMetadataCsvWriter.Write([]);
        }

        int maxTake = Math.Min(Math.Max(1, _options.MaxBatchSize), ExportHardCap);
        int effectiveSkip = Math.Max(0, skip);
        int effectiveTake = take <= 0 ? maxTake : Math.Min(take, maxTake);

        (IReadOnlyList<MediaMetadataIndexDto> items, _) = await _metadataStore
            .QueryAsync(
                new MediaMetadataQuery
                {
                    SortField = MediaOrderSortField.FileSize,
                    SortDirection = MediaOrderSortDirection.Descending,
                    Skip = effectiveSkip,
                    Take = effectiveTake,
                },
                cancellationToken)
            .ConfigureAwait(false);

        if (items.Count == 0)
            return MediaMetadataCsvWriter.Write([]);

        IReadOnlyList<Guid> authorized = await _authorization
            .FilterAuthorizedMediaKeysAsync(user, items.Select(i => i.MediaKey), cancellationToken)
            .ConfigureAwait(false);

        var authorizedSet = new HashSet<Guid>(authorized);
        IReadOnlyList<MediaMetadataIndexDto> filtered = items
            .Where(i => authorizedSet.Contains(i.MediaKey))
            .ToArray();

        return MediaMetadataCsvWriter.Write(filtered);
    }

    private async Task<IReadOnlyList<MediaInsightFileItem>> LoadLargestFilesAsync(
        IUser user,
        CancellationToken cancellationToken)
    {
        // Over-fetch slightly so unauthorized rows can be filtered without shrinking the list too far.
        int candidateTake = Math.Min(Math.Max(LargestFilesTake * 5, LargestFilesTake), Math.Max(_options.MaxBatchSize, LargestFilesTake));

        (IReadOnlyList<MediaMetadataIndexDto> items, _) = await _metadataStore
            .QueryAsync(
                new MediaMetadataQuery
                {
                    SortField = MediaOrderSortField.FileSize,
                    SortDirection = MediaOrderSortDirection.Descending,
                    Skip = 0,
                    Take = candidateTake,
                    MinFileSizeBytes = 1,
                },
                cancellationToken)
            .ConfigureAwait(false);

        if (items.Count == 0)
            return [];

        IReadOnlyList<Guid> authorized = await _authorization
            .FilterAuthorizedMediaKeysAsync(user, items.Select(i => i.MediaKey), cancellationToken)
            .ConfigureAwait(false);

        var authorizedSet = new HashSet<Guid>(authorized);
        return items
            .Where(i => authorizedSet.Contains(i.MediaKey) && i.FileSizeBytes is > 0)
            .Take(LargestFilesTake)
            .Select(i => new MediaInsightFileItem
            {
                MediaKey = i.MediaKey,
                Name = i.MediaName,
                FileSizeBytes = i.FileSizeBytes ?? 0,
                Extension = i.Extension,
                MediaTypeAlias = i.MediaTypeAlias,
            })
            .ToArray();
    }

    private MediaInsights Empty() => new()
    {
        TotalItems = 0,
        TotalBytes = 0,
        CountByMediaType = new Dictionary<string, int>(),
        LargeFileCount = 0,
        MissingMetadataCount = 0,
        DuplicateGroupCount = 0,
        LargeFileThresholdBytes = _options.LargeFileThresholdBytes,
        DuplicateDetectionEnabled = _options.DuplicateDetectionEnabled,
        LargestFiles = [],
    };
}
