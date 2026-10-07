using System.Collections.Concurrent;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// ENV-05 orchestration: snapshot/comparison → dependency analysis.
/// Cache key: SnapshotFingerprint + DependencyGraphSchemaVersion (+ comparison id when applicable).
/// </summary>
public sealed class EnvironmentDependencyService : IEnvironmentDependencyService
{
    private readonly ISnapshotStore _snapshots;
    private readonly IComparisonStore _comparisons;
    private readonly IDependencyStore _store;
    private readonly DependencyAnalysisEngine _engine;
    private readonly ConcurrentDictionary<string, DependencyAnalysis> _cache = new(StringComparer.Ordinal);

    public EnvironmentDependencyService(
        ISnapshotStore snapshots,
        IComparisonStore comparisons,
        IDependencyStore store,
        DependencyAnalysisEngine engine)
    {
        _snapshots = Ensure.NotNull(snapshots, nameof(snapshots));
        _comparisons = Ensure.NotNull(comparisons, nameof(comparisons));
        _store = Ensure.NotNull(store, nameof(store));
        _engine = Ensure.NotNull(engine, nameof(engine));
    }

    public async Task<DependencyAnalysis> AnalyzeSnapshotAsync(
        Guid snapshotId,
        bool persist = true,
        CancellationToken cancellationToken = default)
    {
        EnvironmentSnapshot snapshot = await LoadCompletedSnapshotByIdAsync(snapshotId, cancellationToken).ConfigureAwait(false);
        string cacheKey = CacheKey(snapshot.SnapshotId, snapshot.StateFingerprint, comparisonId: null);

        if (_cache.TryGetValue(cacheKey, out DependencyAnalysis? cached))
        {
            return cached;
        }

        DependencyAnalysis? persisted = await _store
            .GetBySnapshotFingerprintAsync(
                snapshot.SnapshotId,
                snapshot.StateFingerprint,
                DependencyGraphSchemaVersion.CurrentLabel,
                comparisonId: null,
                cancellationToken)
            .ConfigureAwait(false);

        if (persisted is not null)
        {
            _cache[cacheKey] = persisted;
            return persisted;
        }

        DependencyAnalysis analysis = _engine.AnalyzeSnapshot(snapshot);
        if (persist)
        {
            analysis = await _store.SaveAsync(analysis, cancellationToken).ConfigureAwait(false);
        }

        _cache[cacheKey] = analysis;
        return analysis;
    }

    public async Task<DependencyAnalysis> AnalyzeComparisonAsync(
        Guid comparisonId,
        bool persist = true,
        CancellationToken cancellationToken = default)
    {
        EnvironmentComparison comparison = await _comparisons.GetByIdAsync(comparisonId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Comparison '{comparisonId}' was not found.");

        EnvironmentSnapshot source = await LoadCompletedSnapshotAsync(
                comparison.SourceEnvironmentId,
                comparison.SourceSnapshotId,
                cancellationToken)
            .ConfigureAwait(false);
        EnvironmentSnapshot target = await LoadCompletedSnapshotAsync(
                comparison.TargetEnvironmentId,
                comparison.TargetSnapshotId,
                cancellationToken)
            .ConfigureAwait(false);

        string cacheKey = CacheKey(source.SnapshotId, source.StateFingerprint, comparison.Id);
        if (_cache.TryGetValue(cacheKey, out DependencyAnalysis? cached))
        {
            return cached;
        }

        DependencyAnalysis? persisted = await _store
            .GetBySnapshotFingerprintAsync(
                source.SnapshotId,
                source.StateFingerprint,
                DependencyGraphSchemaVersion.CurrentLabel,
                comparison.Id,
                cancellationToken)
            .ConfigureAwait(false);

        if (persisted is not null)
        {
            _cache[cacheKey] = persisted;
            return persisted;
        }

        DependencyAnalysis analysis = _engine.AnalyzeComparison(source, target, comparison);
        if (persist)
        {
            analysis = await _store.SaveAsync(analysis, cancellationToken).ConfigureAwait(false);
        }

        _cache[cacheKey] = analysis;
        return analysis;
    }

    public Task<DependencyAnalysis?> GetAsync(Guid analysisId, CancellationToken cancellationToken = default) =>
        _store.GetByIdAsync(analysisId, cancellationToken);

    public async Task<DependencyNodePage> GetDependenciesAsync(
        Guid snapshotId,
        string identity,
        bool transitive = false,
        SnapshotItemKind? kind = null,
        DependencyType? dependencyType = null,
        DependencyResolution? resolution = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        DependencyAnalysis analysis = await AnalyzeSnapshotAsync(snapshotId, persist: true, cancellationToken)
            .ConfigureAwait(false);
        var graph = new DependencyGraph(analysis.Nodes, analysis.Edges);
        DependencyTraversal.TraversalResult traversal = DependencyTraversal.Forward(graph, identity);
        return PageEdges(analysis, identity, graph, traversal, transitive, kind, dependencyType, resolution, search, skip, take, dependents: false);
    }

    public async Task<DependencyNodePage> GetDependentsAsync(
        Guid snapshotId,
        string identity,
        bool transitive = false,
        SnapshotItemKind? kind = null,
        DependencyType? dependencyType = null,
        DependencyResolution? resolution = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        DependencyAnalysis analysis = await AnalyzeSnapshotAsync(snapshotId, persist: true, cancellationToken)
            .ConfigureAwait(false);
        var graph = new DependencyGraph(analysis.Nodes, analysis.Edges);
        DependencyTraversal.TraversalResult traversal = DependencyTraversal.Reverse(graph, identity);
        return PageEdges(analysis, identity, graph, traversal, transitive, kind, dependencyType, resolution, search, skip, take, dependents: true);
    }

    public async Task<MissingDependencyPage> GetMissingDependenciesAsync(
        Guid comparisonId,
        SnapshotItemKind? kind = null,
        DependencyType? dependencyType = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        DependencyAnalysis analysis = await AnalyzeComparisonAsync(comparisonId, persist: true, cancellationToken)
            .ConfigureAwait(false);

        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);
        IEnumerable<MissingDependency> filtered = analysis.MissingDependencies;
        if (kind is not null)
        {
            filtered = filtered.Where(m => m.RequiredByKind == kind);
        }

        if (dependencyType is not null)
        {
            filtered = filtered.Where(m => m.Type == dependencyType);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(m =>
                m.RequiredByStableKey.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                m.MissingStableKey.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (m.MissingDisplayName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                m.RequiredByDisplayName.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        MissingDependency[] all = filtered.ToArray();
        return new MissingDependencyPage(analysis, all.Skip(skip).Take(take).ToArray(), all.Length);
    }

    private async Task<EnvironmentSnapshot> LoadCompletedSnapshotAsync(
        Guid environmentId,
        Guid snapshotId,
        CancellationToken cancellationToken)
    {
        EnvironmentSnapshot? snapshot = await _snapshots
            .GetByIdAsync(environmentId, snapshotId, cancellationToken)
            .ConfigureAwait(false);
        if (snapshot is null)
        {
            throw new InvalidOperationException($"Snapshot '{snapshotId}' was not found.");
        }

        if (snapshot.Status != SnapshotCaptureStatus.Completed)
        {
            throw new InvalidOperationException($"Snapshot '{snapshotId}' is not Completed.");
        }

        return snapshot;
    }

    private async Task<EnvironmentSnapshot> LoadCompletedSnapshotByIdAsync(
        Guid snapshotId,
        CancellationToken cancellationToken)
    {
        EnvironmentSnapshot? found = await _snapshots.GetBySnapshotIdAsync(snapshotId, cancellationToken).ConfigureAwait(false);
        if (found is null)
        {
            throw new InvalidOperationException($"Snapshot '{snapshotId}' was not found.");
        }

        if (found.Status != SnapshotCaptureStatus.Completed)
        {
            throw new InvalidOperationException($"Snapshot '{snapshotId}' is not Completed.");
        }

        return found;
    }

    private static string CacheKey(Guid snapshotId, string fingerprint, Guid? comparisonId) =>
        comparisonId is null
            ? $"{snapshotId:D}|{fingerprint}|{DependencyGraphSchemaVersion.CurrentLabel}"
            : $"{snapshotId:D}|{fingerprint}|{DependencyGraphSchemaVersion.CurrentLabel}|{comparisonId:D}";

    private static DependencyNodePage PageEdges(
        DependencyAnalysis analysis,
        string root,
        DependencyGraph graph,
        DependencyTraversal.TraversalResult traversal,
        bool transitive,
        SnapshotItemKind? kind,
        DependencyType? dependencyType,
        DependencyResolution? resolution,
        string? search,
        int skip,
        int take,
        bool dependents)
    {
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);

        IReadOnlyList<DependencyEdge> seedEdges = dependents
            ? graph.GetDependents(root)
            : graph.GetDependencies(root);

        var views = new List<DependencyEdgeView>();
        var directTargets = new HashSet<string>(traversal.Direct, StringComparer.Ordinal);

        foreach (DependencyEdge edge in seedEdges)
        {
            string other = dependents ? edge.FromStableKey : edge.ToStableKey;
            graph.TryGetNode(other, out DependencyNode? node);
            views.Add(new DependencyEdgeView(edge, node, IsDirect: true));
        }

        if (transitive)
        {
            foreach (string key in traversal.Transitive)
            {
                if (directTargets.Contains(key))
                {
                    continue;
                }

                // Represent transitive as synthetic view via first connecting edge type Unknown path
                if (!graph.TryGetNode(key, out DependencyNode? node) || node is null)
                {
                    continue;
                }

                var synthetic = new DependencyEdge(
                    dependents ? key : root,
                    dependents ? root : key,
                    DependencyType.ConfigurationReference,
                    DependencyRequirement.Required,
                    DependencyResolution.Resolved,
                    MatchConfidence.None,
                    "transitive",
                    node.DisplayName,
                    "Transitive dependency");
                views.Add(new DependencyEdgeView(synthetic, node, IsDirect: false));
            }
        }

        IEnumerable<DependencyEdgeView> filtered = views;
        if (kind is not null)
        {
            filtered = filtered.Where(v => v.ToNode?.Kind == kind || (dependents && graph.TryGetNode(v.Edge.FromStableKey, out DependencyNode? n) && n?.Kind == kind));
        }

        if (dependencyType is not null)
        {
            filtered = filtered.Where(v => v.Edge.Type == dependencyType.Value || !v.IsDirect);
        }

        if (resolution is not null)
        {
            filtered = filtered.Where(v => v.Edge.Resolution == resolution.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            filtered = filtered.Where(v =>
                v.Edge.FromStableKey.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                v.Edge.ToStableKey.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (v.ToNode?.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (v.Edge.ToDisplayName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        DependencyEdgeView[] all = filtered
            .OrderBy(v => v.IsDirect ? 0 : 1)
            .ThenBy(v => v.Edge.FromStableKey, StringComparer.Ordinal)
            .ThenBy(v => v.Edge.ToStableKey, StringComparer.Ordinal)
            .ToArray();

        return new DependencyNodePage(
            analysis,
            root,
            all.Skip(skip).Take(take).ToArray(),
            all.Length,
            traversal.Truncated || analysis.Truncated);
    }
}
