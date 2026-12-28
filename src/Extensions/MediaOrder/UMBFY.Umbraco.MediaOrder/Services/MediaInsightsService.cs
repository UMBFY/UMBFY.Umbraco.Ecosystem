using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

/// <summary>
/// Library figures from the metadata index, always limited in SQL to the caller's media start nodes: a user with a
/// restricted start node never sees counts, sizes or names of media outside it.
/// </summary>
public sealed class MediaInsightsService : IMediaInsightsService
{
    private const int ListTake = 10;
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

        MediaAccessScope scope = _authorization.GetScope(user);
        if (!_options.InsightsEnabled || scope.IsEmpty)
            return Empty(scope);

        long total = await _metadataStore.CountAsync(scope, cancellationToken).ConfigureAwait(false);
        long totalBytes = await _metadataStore.SumFileSizeAsync(scope, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<MediaTypeStats> types = await _metadataStore.GetTypeStatsAsync(scope, cancellationToken).ConfigureAwait(false);
        long largeFiles = await _metadataStore
            .CountLargeFilesAsync(_options.LargeFileThresholdBytes, scope, cancellationToken)
            .ConfigureAwait(false);
        long missing = await _metadataStore.CountMissingMetadataAsync(scope, cancellationToken).ConfigureAwait(false);
        long duplicateGroups = _options.DuplicateDetectionEnabled
            ? await _metadataStore.CountDuplicateGroupsAsync(scope, cancellationToken).ConfigureAwait(false)
            : 0;

        (_, long failed) = await _metadataStore
            .QueryAsync(new MediaMetadataQuery { Scope = scope, IndexFailedOnly = true, Take = 1 }, cancellationToken)
            .ConfigureAwait(false);

        return new MediaInsights
        {
            TotalItems = total,
            TotalBytes = totalBytes,
            CountByMediaType = types.ToDictionary(t => t.MediaTypeAlias, t => t.Count, StringComparer.OrdinalIgnoreCase),
            Types = types
                .Select(t => new MediaInsightTypeStat { MediaTypeAlias = t.MediaTypeAlias, Count = t.Count, TotalBytes = t.TotalBytes })
                .ToArray(),
            LargeFileCount = largeFiles,
            MissingMetadataCount = missing,
            DuplicateGroupCount = duplicateGroups,
            LargeFileThresholdBytes = _options.LargeFileThresholdBytes,
            DuplicateDetectionEnabled = _options.DuplicateDetectionEnabled,
            IsScoped = !scope.Unrestricted,
            FailedCount = failed,
            LargestFiles = await LoadListAsync(scope, MediaOrderSortField.FileSize, minFileSize: 1, cancellationToken).ConfigureAwait(false),
            RecentUploads = await LoadListAsync(scope, MediaOrderSortField.CreateDate, minFileSize: null, cancellationToken).ConfigureAwait(false),
        };
    }

    public async Task<string> ExportIndexCsvAsync(
        IUser user,
        int skip = 0,
        int take = 0,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        MediaAccessScope scope = _authorization.GetScope(user);
        if (!_options.InsightsEnabled || scope.IsEmpty)
            return MediaMetadataCsvWriter.Write([]);

        int maxTake = Math.Min(Math.Max(1, _options.MaxBatchSize), ExportHardCap);
        int effectiveSkip = Math.Max(0, skip);
        int effectiveTake = take <= 0 ? maxTake : Math.Min(take, maxTake);

        (IReadOnlyList<MediaMetadataIndexDto> items, _) = await _metadataStore
            .QueryAsync(
                new MediaMetadataQuery
                {
                    Scope = scope,
                    SortField = MediaOrderSortField.FileSize,
                    SortDirection = MediaOrderSortDirection.Descending,
                    Skip = effectiveSkip,
                    Take = effectiveTake,
                },
                cancellationToken)
            .ConfigureAwait(false);

        return MediaMetadataCsvWriter.Write(items);
    }

    private async Task<IReadOnlyList<MediaInsightFileItem>> LoadListAsync(
        MediaAccessScope scope,
        string sortField,
        long? minFileSize,
        CancellationToken cancellationToken)
    {
        (IReadOnlyList<MediaMetadataIndexDto> items, _) = await _metadataStore
            .QueryAsync(
                new MediaMetadataQuery
                {
                    Scope = scope,
                    SortField = sortField,
                    SortDirection = MediaOrderSortDirection.Descending,
                    Skip = 0,
                    Take = ListTake,
                    MinFileSizeBytes = minFileSize,
                },
                cancellationToken)
            .ConfigureAwait(false);

        return items
            .Select(i => new MediaInsightFileItem
            {
                MediaKey = i.MediaKey,
                Name = i.MediaName,
                FileSizeBytes = i.FileSizeBytes ?? 0,
                Extension = i.Extension,
                MediaTypeAlias = i.MediaTypeAlias,
                CreateDateUtc = i.CreateDateUtc,
            })
            .ToArray();
    }

    private MediaInsights Empty(MediaAccessScope scope) => new()
    {
        TotalItems = 0,
        TotalBytes = 0,
        CountByMediaType = new Dictionary<string, int>(),
        LargeFileCount = 0,
        MissingMetadataCount = 0,
        DuplicateGroupCount = 0,
        LargeFileThresholdBytes = _options.LargeFileThresholdBytes,
        DuplicateDetectionEnabled = _options.DuplicateDetectionEnabled,
        IsScoped = !scope.Unrestricted,
    };
}
