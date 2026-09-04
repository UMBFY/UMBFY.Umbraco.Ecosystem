using System.Runtime.CompilerServices;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

public interface IDependencyIndexContentEnumerator
{
    IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(CancellationToken cancellationToken = default);
}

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
        foreach (var root in _contentService.GetRootContent())
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return ContentPropertyMapper.Map(root);

            await foreach (var descendant in EnumerateContentDescendantsAsync(root.Id, cancellationToken)
                               .ConfigureAwait(false))
            {
                yield return descendant;
            }
        }

        foreach (var root in _mediaService.GetRootMedia())
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return ContentPropertyMapper.Map(root);

            await foreach (var descendant in EnumerateMediaDescendantsAsync(root.Id, cancellationToken)
                               .ConfigureAwait(false))
            {
                yield return descendant;
            }
        }
    }

    private async IAsyncEnumerable<DependencyScanRequest> EnumerateContentDescendantsAsync(
        int rootId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        long pageIndex = 0;
        long total;
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = _contentService.GetPagedDescendants(rootId, pageIndex, _batchSize, out total);
            foreach (var child in page)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return ContentPropertyMapper.Map(child);
            }

            pageIndex++;
            await Task.Yield();
        }
        while (pageIndex * _batchSize < total);
    }

    private async IAsyncEnumerable<DependencyScanRequest> EnumerateMediaDescendantsAsync(
        int rootId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        long pageIndex = 0;
        long total;
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = _mediaService.GetPagedDescendants(rootId, pageIndex, _batchSize, out total);
            foreach (var child in page)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return ContentPropertyMapper.Map(child);
            }

            pageIndex++;
            await Task.Yield();
        }
        while (pageIndex * _batchSize < total);
    }
}
