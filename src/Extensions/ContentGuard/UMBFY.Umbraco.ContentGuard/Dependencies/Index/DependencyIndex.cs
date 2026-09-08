using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Realtime;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

public sealed class DependencyIndex : IDependencyIndex
{
    private readonly IDependencyEngine _engine;
    private readonly IDependencyIndexStore _store;
    private readonly IDependencyIndexContentEnumerator _enumerator;
    private readonly IContentGuardIndexSchemaInitializer _schema;
    private readonly IContentGuardInvalidationPublisher _invalidation;
    private readonly ILogger<DependencyIndex> _logger;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _rebuildGate = new(1, 1);
    private int _suppressIncrementalInvalidation;

    public DependencyIndex(
        IDependencyEngine engine,
        IDependencyIndexStore store,
        IDependencyIndexContentEnumerator enumerator,
        ILogger<DependencyIndex> logger,
        TimeProvider? time = null,
        IContentGuardIndexSchemaInitializer? schemaInitializer = null,
        IContentGuardInvalidationPublisher? invalidationPublisher = null)
    {
        _engine = engine;
        _store = store;
        _enumerator = enumerator;
        _schema = schemaInitializer ?? NoOpContentGuardIndexSchemaInitializer.Instance;
        _invalidation = invalidationPublisher ?? NullContentGuardInvalidationPublisher.Instance;
        _logger = logger;
        _time = time ?? TimeProvider.System;
    }

    public async Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(
        Guid sourceKey,
        CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
        return await _store.GetBySourceAsync(sourceKey, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromManyAsync(
        IReadOnlyCollection<Guid> sourceKeys,
        CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
        return await _store.GetBySourcesAsync(sourceKeys, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
        return await _store.GetByTargetAsync(targetKey, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfManyAsync(
        IReadOnlyCollection<Guid> targetKeys,
        CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
        return await _store.GetByTargetsAsync(targetKeys, cancellationToken).ConfigureAwait(false);
    }

    public async Task<PagedDependencyEdges> GetDependentsOfPagedAsync(
        Guid targetKey,
        int skip,
        int take,
        IReadOnlyCollection<Guid>? sourceKeys = null,
        CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
        return await _store
            .GetByTargetPagedAsync(targetKey, skip, take, sourceKeys, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Guid>> GetDistinctDependentSourceKeysAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
        return await _store.GetDistinctSourceKeysByTargetAsync(targetKey, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
        return await _store.GetAllEdgesPagedAsync(skip, take, cancellationToken).ConfigureAwait(false);
    }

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
            await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
            var result = _engine.Analyze(request);
            var now = _time.GetUtcNow();
            var edges = result.Dependencies
                .Select(d => IndexedDependencyEdge.From(d, now))
                .GroupBy(e => e.EdgeKey, StringComparer.Ordinal)
                .Select(g => g.First())
                .ToList();

            await _store.ReplaceSourceEdgesAsync(request.ContentKey, edges, cancellationToken)
                .ConfigureAwait(false);

            await PublishDependencyChangedAsync(request.ContentKey, cancellationToken).ConfigureAwait(false);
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

            await SafeSetErrorAsync(IndexErrorCodes.IndexingFailure, cancellationToken).ConfigureAwait(false);
            return DependencyIndexUpdateResult.Failed(IndexErrorCodes.IndexingFailure);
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
            await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
            var deduped = edges
                .GroupBy(e => e.EdgeKey, StringComparer.Ordinal)
                .Select(g => g.First())
                .ToList();

            await _store.ReplaceSourceEdgesAsync(sourceKey, deduped, cancellationToken)
                .ConfigureAwait(false);
            await PublishDependencyChangedAsync(sourceKey, cancellationToken).ConfigureAwait(false);
            return DependencyIndexUpdateResult.Success(deduped.Count);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard failed to replace dependencies for source {SourceKey}", sourceKey);
            await SafeSetErrorAsync(IndexErrorCodes.IndexingFailure, cancellationToken).ConfigureAwait(false);
            return DependencyIndexUpdateResult.Failed(IndexErrorCodes.IndexingFailure);
        }
    }

    public async Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default)
    {
        try
        {
            await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
            await _store.RemoveSourceAsync(sourceKey, cancellationToken).ConfigureAwait(false);
            await PublishDependencyChangedAsync(sourceKey, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard failed to remove indexed source {SourceKey}", sourceKey);
            await SafeSetErrorAsync(IndexErrorCodes.IndexingFailure, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<DependencyIndexRebuildResult> RebuildAsync(CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);

        // Serialize rebuilds: overlapping callers wait or cancel with the request token.
        await _rebuildGate.WaitAsync(cancellationToken).ConfigureAwait(false);

        var failures = new List<DependencyIndexItemFailure>();
        var liveSources = new HashSet<Guid>();
        var sourcesScanned = 0;
        var sourcesIndexed = 0;
        var edgesWritten = 0;
        var cancelled = false;
        var staleRemoved = 0;
        int? totalSources = null;

        try
        {
            Interlocked.Exchange(ref _suppressIncrementalInvalidation, 1);
            var startedUtc = _time.GetUtcNow();
            await _store
                .SetMetaAsync(ContentGuardIndexConstants.MetaRebuildInProgress, "1", CancellationToken.None)
                .ConfigureAwait(false);
            await _store
                .SetMetaAsync(ContentGuardIndexConstants.MetaLastError, null, CancellationToken.None)
                .ConfigureAwait(false);
            await _store
                .SetMetaAsync(
                    ContentGuardIndexConstants.MetaRebuildStartedUtc,
                    startedUtc.ToString("O"),
                    CancellationToken.None)
                .ConfigureAwait(false);
            await _store
                .SetMetaAsync(ContentGuardIndexConstants.MetaRebuildProcessedSources, "0", CancellationToken.None)
                .ConfigureAwait(false);
            await _store
                .SetMetaAsync(ContentGuardIndexConstants.MetaRebuildLastProgressUtc, startedUtc.ToString("O"), CancellationToken.None)
                .ConfigureAwait(false);

            try
            {
                totalSources = await TryEstimateTotalAsync(cancellationToken).ConfigureAwait(false);
                await _store
                    .SetMetaAsync(
                        ContentGuardIndexConstants.MetaRebuildTotalSources,
                        totalSources?.ToString(),
                        CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Content Guard could not estimate rebuild total sources");
                totalSources = null;
                await _store
                    .SetMetaAsync(ContentGuardIndexConstants.MetaRebuildTotalSources, null, CancellationToken.None)
                    .ConfigureAwait(false);
            }

            await _invalidation.PublishAsync(
                    ContentGuardChangedEvent.Create(
                        ContentGuardChangeKind.IndexRebuilding,
                        time: _time,
                        index: new ContentGuardIndexProgressHint(
                            "rebuilding",
                            0,
                            totalSources,
                            0)),
                    CancellationToken.None)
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
                                update.Error ?? IndexErrorCodes.IndexingFailure));
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        failures.Add(new DependencyIndexItemFailure(
                            request.ContentKey,
                            IndexErrorCodes.IndexingFailure));
                        _logger.LogWarning(
                            ex,
                            "Content Guard rebuild skipped source {SourceKey}",
                            request.ContentKey);
                    }

                    if (sourcesScanned % ContentGuardIndexConstants.DefaultRebuildBatchSize == 0)
                    {
                        await PublishRebuildProgressAsync(
                                sourcesScanned,
                                totalSources,
                                edgesWritten,
                                CancellationToken.None)
                            .ConfigureAwait(false);
                    }
                }

                // Final in-progress tick so UI can show processed == total before Ready.
                if (sourcesScanned > 0
                    && sourcesScanned % ContentGuardIndexConstants.DefaultRebuildBatchSize != 0)
                {
                    await PublishRebuildProgressAsync(
                            sourcesScanned,
                            totalSources,
                            edgesWritten,
                            CancellationToken.None)
                        .ConfigureAwait(false);
                }

                var beforeSources = (await _store.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false))
                    .SourceCount;
                await _store.RemoveSourcesNotInAsync(liveSources, cancellationToken).ConfigureAwait(false);
                var afterSources = (await _store.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false))
                    .SourceCount;
                staleRemoved = Math.Max(0, beforeSources - afterSources);

                var completedUtc = _time.GetUtcNow().ToString("O");
                await _store.SetMetaAsync(
                        ContentGuardIndexConstants.MetaLastRebuildUtc,
                        completedUtc,
                        cancellationToken)
                    .ConfigureAwait(false);

                if (failures.Count > 0)
                {
                    await SafeSetErrorAsync(
                            $"{IndexErrorCodes.RebuildIncomplete}:{failures.Count}",
                            cancellationToken)
                        .ConfigureAwait(false);
                    _logger.LogWarning(
                        "Content Guard dependency index rebuild completed with {FailureCount} source failures",
                        failures.Count);
                    await ClearRebuildProgressMetaAsync(CancellationToken.None).ConfigureAwait(false);
                    await _invalidation.PublishAsync(
                            ContentGuardChangedEvent.Create(ContentGuardChangeKind.IndexFailed, time: _time),
                            CancellationToken.None)
                        .ConfigureAwait(false);
                }
                else
                {
                    // Empty sites never call ReplaceSourceEdgesAsync; still mark success so
                    // Where Used does not stay permanently "out of date" after a clean rebuild.
                    await _store
                        .SetMetaAsync(ContentGuardIndexConstants.MetaLastSuccessUtc, completedUtc, cancellationToken)
                        .ConfigureAwait(false);
                    await _store
                        .SetMetaAsync(ContentGuardIndexConstants.MetaLastError, null, cancellationToken)
                        .ConfigureAwait(false);
                    _logger.LogInformation(
                        "Content Guard dependency index rebuild completed. Scanned={Scanned}, Indexed={Indexed}, Edges={Edges}",
                        sourcesScanned,
                        sourcesIndexed,
                        edgesWritten);
                    await ClearRebuildProgressMetaAsync(CancellationToken.None).ConfigureAwait(false);
                    await _invalidation.PublishAsync(
                            ContentGuardChangedEvent.Create(ContentGuardChangeKind.IndexReady, time: _time),
                            CancellationToken.None)
                        .ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
                _logger.LogInformation(
                    "Content Guard dependency index rebuild was cancelled after {Scanned} sources",
                    sourcesScanned);
                await SafeSetErrorAsync(IndexErrorCodes.RebuildCancelled, CancellationToken.None)
                    .ConfigureAwait(false);
                await ClearRebuildProgressMetaAsync(CancellationToken.None).ConfigureAwait(false);
                await _invalidation.PublishAsync(
                        ContentGuardChangedEvent.Create(ContentGuardChangeKind.IndexFailed, time: _time),
                        CancellationToken.None)
                    .ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            Interlocked.Exchange(ref _suppressIncrementalInvalidation, 0);
            // Always clear the in-progress flag with an uncancellable token so cancel/shutdown
            // cannot leave MetaRebuildInProgress stuck as "1".
            try
            {
                await _store
                    .SetMetaAsync(ContentGuardIndexConstants.MetaRebuildInProgress, null, CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Content Guard could not clear rebuild-in-progress metadata");
            }

            _rebuildGate.Release();
        }

        return new DependencyIndexRebuildResult
        {
            SourcesScanned = sourcesScanned,
            SourcesIndexed = sourcesIndexed,
            SourcesFailed = failures.Count,
            EdgesWritten = edgesWritten,
            StaleSourcesRemoved = staleRemoved,
            Cancelled = cancelled,
            Failures = failures,
            CompletedUtc = _time.GetUtcNow(),
        };
    }

    private async Task<int?> TryEstimateTotalAsync(CancellationToken cancellationToken)
    {
        var estimate = await _enumerator.TryEstimateTotalAsync(cancellationToken).ConfigureAwait(false);
        if (estimate is null)
            return null;
        if (estimate < 0 || estimate > int.MaxValue)
            return null;
        return (int)estimate.Value;
    }

    private async Task PublishRebuildProgressAsync(
        int processed,
        int? total,
        int relationships,
        CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow().ToString("O");
        await _store
            .SetMetaAsync(ContentGuardIndexConstants.MetaRebuildProcessedSources, processed.ToString(), cancellationToken)
            .ConfigureAwait(false);
        await _store
            .SetMetaAsync(ContentGuardIndexConstants.MetaRebuildLastProgressUtc, now, cancellationToken)
            .ConfigureAwait(false);
        if (total is not null)
        {
            await _store
                .SetMetaAsync(ContentGuardIndexConstants.MetaRebuildTotalSources, total.Value.ToString(), cancellationToken)
                .ConfigureAwait(false);
        }

        await _invalidation.PublishAsync(
                ContentGuardChangedEvent.Create(
                    ContentGuardChangeKind.IndexProgress,
                    time: _time,
                    index: new ContentGuardIndexProgressHint(
                        "rebuilding",
                        processed,
                        total,
                        relationships)),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task ClearRebuildProgressMetaAsync(CancellationToken cancellationToken)
    {
        await _store.SetMetaAsync(ContentGuardIndexConstants.MetaRebuildStartedUtc, null, cancellationToken)
            .ConfigureAwait(false);
        await _store.SetMetaAsync(ContentGuardIndexConstants.MetaRebuildProcessedSources, null, cancellationToken)
            .ConfigureAwait(false);
        await _store.SetMetaAsync(ContentGuardIndexConstants.MetaRebuildTotalSources, null, cancellationToken)
            .ConfigureAwait(false);
        await _store.SetMetaAsync(ContentGuardIndexConstants.MetaRebuildLastProgressUtc, null, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(
        CancellationToken cancellationToken = default)
    {
        await EnsureSchemaAsync(cancellationToken).ConfigureAwait(false);
        var diagnostics = await _store.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);

        // Restart recovery: a stuck RebuildInProgress flag with no in-process rebuild owner
        // must not report "rebuilding forever".
        if (diagnostics.IsRebuilding && _rebuildGate.CurrentCount == 1)
        {
            _logger.LogWarning(
                "Content Guard clearing interrupted rebuild-in-progress flag after process restart");
            await _store
                .SetMetaAsync(ContentGuardIndexConstants.MetaRebuildInProgress, null, CancellationToken.None)
                .ConfigureAwait(false);
            await SafeSetErrorAsync(IndexErrorCodes.RebuildInterrupted, CancellationToken.None)
                .ConfigureAwait(false);
            diagnostics = await _store.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
        }

        return diagnostics;
    }

    private Task EnsureSchemaAsync(CancellationToken cancellationToken) =>
        _schema.EnsureAsync(cancellationToken);

    private Task PublishDependencyChangedAsync(Guid sourceKey, CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _suppressIncrementalInvalidation) != 0)
            return Task.CompletedTask;

        return _invalidation.PublishAsync(
            ContentGuardChangedEvent.Create(
                ContentGuardChangeKind.DependencyChanged,
                sourceKey: sourceKey,
                time: _time),
            cancellationToken);
    }

    private async Task SafeSetErrorAsync(string code, CancellationToken cancellationToken)
    {
        try
        {
            await _store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, code, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Content Guard could not persist index error metadata");
        }
    }
}

internal static class IndexErrorCodes
{
    public const string IndexingFailure = "IndexingFailure";
    public const string RebuildCancelled = "RebuildCancelled";
    public const string RebuildIncomplete = "RebuildIncomplete";
    public const string RebuildInterrupted = "RebuildInterrupted";
    public const string RebuildEmptyOnPopulatedSite = "RebuildEmptyOnPopulatedSite";
}
