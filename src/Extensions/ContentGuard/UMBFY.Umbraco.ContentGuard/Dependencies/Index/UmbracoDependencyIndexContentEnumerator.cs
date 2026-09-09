using System.Runtime.CompilerServices;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

public interface IDependencyIndexContentEnumerator
{
    IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Cheap total estimate for rebuild progress. Null when unknown.
    /// </summary>
    Task<long?> TryEstimateTotalAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<long?>(null);
}

/// <summary>
/// Batched enumeration of all content and media under the Umbraco system root.
/// Uses document-store APIs (not published cache) so draft and published values are indexed.
/// </summary>
public sealed class UmbracoDependencyIndexContentEnumerator : IDependencyIndexContentEnumerator
{
    private readonly IContentService _contentService;
    private readonly IMediaService _mediaService;
    private readonly int _batchSize;

    public UmbracoDependencyIndexContentEnumerator(
        IContentService contentService,
        IMediaService mediaService,
        int batchSize = ContentGuardIndexConstants.DefaultRebuildBatchSize)
    {
        _contentService = contentService;
        _mediaService = mediaService;
        _batchSize = Math.Max(1, batchSize);
    }

    public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        // Single paged walk from System.Root includes every root and descendant.
        // Prefer this over GetRootContent()+per-root descendants for existing-site completeness.
        await foreach (var request in EnumerateContentTreeAsync(cancellationToken).ConfigureAwait(false))
            yield return request;

        await foreach (var request in EnumerateMediaTreeAsync(cancellationToken).ConfigureAwait(false))
            yield return request;
    }

    public Task<long?> TryEstimateTotalAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            _ = _contentService.GetPagedDescendants(Constants.System.Root, 0, 1, out var contentTotal);
            _ = _mediaService.GetPagedDescendants(Constants.System.Root, 0, 1, out var mediaTotal);
            var total = contentTotal + mediaTotal;
            return Task.FromResult<long?>(total >= 0 ? total : null);
        }
        catch
        {
            return Task.FromResult<long?>(null);
        }
    }

    private async IAsyncEnumerable<DependencyScanRequest> EnumerateContentTreeAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        long pageIndex = 0;
        long total;
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = _contentService.GetPagedDescendants(
                Constants.System.Root,
                pageIndex,
                _batchSize,
                out total);
            foreach (var item in page)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Rehydrate by key via IContentServiceBase.GetById(Guid) (U17/U18-safe).
                // Paged descendants can omit property values on some hosts; ContentSaved always
                // receives a fully loaded entity — rebuild must match.
                IContentServiceBase<IContent> contentLookup = _contentService;
                var full = contentLookup.GetById(item.Key) ?? item;
                yield return ContentPropertyMapper.Map(full);
            }

            pageIndex++;
            await Task.Yield();
        }
        while (pageIndex * _batchSize < total);
    }

    private async IAsyncEnumerable<DependencyScanRequest> EnumerateMediaTreeAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        long pageIndex = 0;
        long total;
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = _mediaService.GetPagedDescendants(
                Constants.System.Root,
                pageIndex,
                _batchSize,
                out total);
            foreach (var item in page)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IContentServiceBase<IMedia> mediaLookup = _mediaService;
                var full = mediaLookup.GetById(item.Key) ?? item;
                yield return ContentPropertyMapper.Map(full);
            }

            pageIndex++;
            await Task.Yield();
        }
        while (pageIndex * _batchSize < total);
    }
}
