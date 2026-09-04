using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

public sealed class DependencyIndex : IDependencyIndex
{
    private readonly IDependencyEngine _engine;
    private readonly IDependencyIndexStore _store;
    private readonly IDependencyIndexContentEnumerator _enumerator;
    private readonly ILogger<DependencyIndex> _logger;
    private readonly TimeProvider _time;

    public DependencyIndex(
        IDependencyEngine engine,
        IDependencyIndexStore store,
        IDependencyIndexContentEnumerator enumerator,
        ILogger<DependencyIndex> logger,
        TimeProvider? time = null)
    {
        _engine = engine;
        _store = store;
        _enumerator = enumerator;
        _logger = logger;
        _time = time ?? TimeProvider.System;
    }

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(
        Guid sourceKey,
        CancellationToken cancellationToken = default) =>
        _store.GetBySourceAsync(sourceKey, cancellationToken);

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromManyAsync(
        IReadOnlyCollection<Guid> sourceKeys,
        CancellationToken cancellationToken = default) =>
        _store.GetBySourcesAsync(sourceKeys, cancellationToken);

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default) =>
        _store.GetByTargetAsync(targetKey, cancellationToken);

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfManyAsync(
        IReadOnlyCollection<Guid> targetKeys,
        CancellationToken cancellationToken = default) =>
        _store.GetByTargetsAsync(targetKeys, cancellationToken);

    public Task<PagedDependencyEdges> GetDependentsOfPagedAsync(
        Guid targetKey,
        int skip,
        int take,
        IReadOnlyCollection<Guid>? sourceKeys = null,
        CancellationToken cancellationToken = default) =>
        _store.GetByTargetPagedAsync(targetKey, skip, take, sourceKeys, cancellationToken);

    public Task<IReadOnlyList<Guid>> GetDistinctDependentSourceKeysAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default) =>
        _store.GetDistinctSourceKeysByTargetAsync(targetKey, cancellationToken);

    public Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default) =>
        _store.GetAllEdgesPagedAsync(skip, take, cancellationToken);

    public Task<DependencyIndexUpdateResult> IndexSourceAsync(
        IContentBase content,
        CancellationToken cancellationToken = default)
    {
        var request = ContentPropertyMapper.Map(content);
        return IndexSourceAsync(request, cancellationToken);
    }

    public async Task<DependencyIndexUpdateResult> IndexSourceAsync(
        DependencyScanRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = _engine.Analyze(request);
            var now = _time.GetUtcNow();
            var edges = result.Dependencies
                .Select(d => IndexedDependencyEdge.From(d, now))
                .GroupBy(e => e.EdgeKey, StringComparer.Ordinal)
                .Select(g => g.First())
                .ToList();

            await _store.ReplaceSourceEdgesAsync(request.ContentKey, edges, cancellationToken)
                .ConfigureAwait(false);

            return DependencyIndexUpdateResult.Success(edges.Count);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Content Guard failed to index dependencies for source {SourceKey}",
                request.ContentKey);

            await SafeSetErrorAsync(ex.Message, cancellationToken).ConfigureAwait(false);
            return DependencyIndexUpdateResult.Failed(ex.Message);
        }
    }

    public async Task<DependencyIndexUpdateResult> ReplaceSourceDependenciesAsync(
        Guid sourceKey,
        IReadOnlyList<IndexedDependencyEdge> edges,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var deduped = edges
                .GroupBy(e => e.EdgeKey, StringComparer.Ordinal)
                .Select(g => g.First())
                .ToList();

            await _store.ReplaceSourceEdgesAsync(sourceKey, deduped, cancellationToken)
                .ConfigureAwait(false);
            return DependencyIndexUpdateResult.Success(deduped.Count);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard failed to replace dependencies for source {SourceKey}", sourceKey);
            await SafeSetErrorAsync(ex.Message, cancellationToken).ConfigureAwait(false);
            return DependencyIndexUpdateResult.Failed(ex.Message);
        }
    }

    public async Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default)
    {
        try
        {
            await _store.RemoveSourceAsync(sourceKey, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard failed to remove indexed source {SourceKey}", sourceKey);
            await SafeSetErrorAsync(ex.Message, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<DependencyIndexRebuildResult> RebuildAsync(CancellationToken cancellationToken = default)
    {
        var failures = new List<DependencyIndexItemFailure>();
        var liveSources = new HashSet<Guid>();
        var sourcesScanned = 0;
        var sourcesIndexed = 0;
        var edgesWritten = 0;
        var cancelled = false;

        await _store.SetMetaAsync(ContentGuardIndexConstants.MetaRebuildInProgress, "1", cancellationToken)
            .ConfigureAwait(false);

        try
        {
            await foreach (var request in _enumerator.EnumerateAsync(cancellationToken).ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                sourcesScanned++;
                liveSources.Add(request.ContentKey);

                try
                {
                    var update = await IndexSourceAsync(request, cancellationToken).ConfigureAwait(false);
                    if (update.Succeeded)
                    {
                        sourcesIndexed++;
                        edgesWritten += update.EdgesWritten;
                    }
                    else
                    {
                        failures.Add(new DependencyIndexItemFailure(
                            request.ContentKey,
                            update.Error ?? "Unknown indexing failure"));
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    failures.Add(new DependencyIndexItemFailure(request.ContentKey, ex.Message));
                    _logger.LogWarning(
                        ex,
                        "Content Guard rebuild skipped source {SourceKey}",
                        request.ContentKey);
                }
            }

            await _store.RemoveSourcesNotInAsync(liveSources, cancellationToken).ConfigureAwait(false);
            await _store.SetMetaAsync(
                    ContentGuardIndexConstants.MetaLastRebuildUtc,
                    _time.GetUtcNow().ToString("O"),
                    cancellationToken)
                .ConfigureAwait(false);
            await _store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, null, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
            _logger.LogInformation("Content Guard dependency index rebuild was cancelled after {Scanned} sources", sourcesScanned);
            throw;
        }
        finally
        {
            await _store.SetMetaAsync(ContentGuardIndexConstants.MetaRebuildInProgress, null, cancellationToken)
                .ConfigureAwait(false);
        }

        var staleRemoved = 0;
        // Stale removal count is approximate: pre/post source counts could be compared by callers.
        var completed = _time.GetUtcNow();
        return new DependencyIndexRebuildResult
        {
            SourcesScanned = sourcesScanned,
            SourcesIndexed = sourcesIndexed,
            SourcesFailed = failures.Count,
            EdgesWritten = edgesWritten,
            StaleSourcesRemoved = staleRemoved,
            Cancelled = cancelled,
            Failures = failures,
            CompletedUtc = completed,
        };
    }

    public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default) =>
        _store.GetDiagnosticsAsync(cancellationToken);

    private async Task SafeSetErrorAsync(string message, CancellationToken cancellationToken)
    {
        try
        {
            await _store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, message, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Content Guard could not persist index error metadata");
        }
    }
}
