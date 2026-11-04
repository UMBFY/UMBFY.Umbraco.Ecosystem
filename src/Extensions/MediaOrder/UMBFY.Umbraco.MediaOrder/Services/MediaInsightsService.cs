using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Persistence;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.MediaOrder.Services;

public sealed class MediaInsightsService : IMediaInsightsService
{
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
        };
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
    };
}
