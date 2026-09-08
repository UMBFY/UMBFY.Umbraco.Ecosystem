using System.Collections.Concurrent;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Process-local store for unit tests. Production uses <see cref="Persistence.NPocoDependencyIndexStore"/>.
/// </summary>
public sealed class InMemoryDependencyIndexStore : IDependencyIndexStore
{
    private readonly object _gate = new();
    private readonly Dictionary<Guid, List<IndexedDependencyEdge>> _bySource = new();
    private readonly ConcurrentDictionary<string, string?> _meta = new();

    public Task ReplaceSourceEdgesAsync(
        Guid sourceKey,
        IReadOnlyList<IndexedDependencyEdge> edges,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var deduped = Deduplicate(edges);
            _bySource[sourceKey] = deduped;
        }

        _meta[ContentGuardIndexConstants.MetaLastSuccessUtc] = DateTimeOffset.UtcNow.ToString("O");
        _meta.TryRemove(ContentGuardIndexConstants.MetaLastError, out _);
        return Task.CompletedTask;
    }

    public Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _bySource.Remove(sourceKey);
        }

        return Task.CompletedTask;
    }

    public Task RemoveSourcesNotInAsync(
        IReadOnlyCollection<Guid> liveSourceKeys,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var live = liveSourceKeys as HashSet<Guid> ?? liveSourceKeys.ToHashSet();
        lock (_gate)
        {
            foreach (var key in _bySource.Keys.Where(k => !live.Contains(k)).ToList())
                _bySource.Remove(key);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetBySourceAsync(
        Guid sourceKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>(
                _bySource.TryGetValue(sourceKey, out var list) ? list.ToList() : []);
        }
    }

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetByTargetAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>(
                OrderEdges(_bySource.Values.SelectMany(v => v).Where(e => e.TargetKey == targetKey)).ToList());
        }
    }

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetByTargetsAsync(
        IReadOnlyCollection<Guid> targetKeys,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(targetKeys);
        if (targetKeys.Count == 0)
            return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        var set = targetKeys as HashSet<Guid> ?? targetKeys.ToHashSet();
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>(
                OrderEdges(_bySource.Values.SelectMany(v => v).Where(e => set.Contains(e.TargetKey))).ToList());
        }
        }

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetBySourcesAsync(
        IReadOnlyCollection<Guid> sourceKeys,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(sourceKeys);
        if (sourceKeys.Count == 0)
            return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        var set = sourceKeys as HashSet<Guid> ?? sourceKeys.ToHashSet();
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>(
                OrderEdges(set.SelectMany(k => _bySource.TryGetValue(k, out var edges) ? edges : [])).ToList());
        }
    }

    public Task<PagedDependencyEdges> GetByTargetPagedAsync(
        Guid targetKey,
        int skip,
        int take,
        IReadOnlyCollection<Guid>? sourceKeys = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (skip < 0)
            throw new ArgumentOutOfRangeException(nameof(skip));
        if (take < 1)
            throw new ArgumentOutOfRangeException(nameof(take));

        HashSet<Guid>? filter = sourceKeys is null ? null : sourceKeys as HashSet<Guid> ?? sourceKeys.ToHashSet();
        lock (_gate)
        {
            var ordered = OrderEdges(
                    _bySource.Values
                        .SelectMany(v => v)
                        .Where(e => e.TargetKey == targetKey)
                        .Where(e => filter is null || filter.Contains(e.SourceKey)))
                .ToList();

            return Task.FromResult(new PagedDependencyEdges
            {
                Items = ordered.Skip(skip).Take(take).ToList(),
                Total = ordered.Count,
                Skip = skip,
                Take = take,
            });
        }
    }

    public Task<IReadOnlyList<Guid>> GetDistinctSourceKeysByTargetAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var keys = _bySource.Values
                .SelectMany(v => v)
                .Where(e => e.TargetKey == targetKey)
                .Select(e => e.SourceKey)
                .Distinct()
                .OrderBy(k => k)
                .ToList();
            return Task.FromResult<IReadOnlyList<Guid>>(keys);
        }
    }

    public Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (skip < 0)
            throw new ArgumentOutOfRangeException(nameof(skip));
        if (take < 1)
            throw new ArgumentOutOfRangeException(nameof(take));

        lock (_gate)
        {
            var ordered = OrderEdges(_bySource.Values.SelectMany(v => v)).ToList();
            return Task.FromResult(new PagedDependencyEdges
            {
                Items = ordered.Skip(skip).Take(take).ToList(),
                Total = ordered.Count,
                Skip = skip,
                Take = take,
            });
        }
    }

    public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var edges = _bySource.Values.Sum(v => v.Count);
            var rebuilding = string.Equals(
                _meta.GetValueOrDefault(ContentGuardIndexConstants.MetaRebuildInProgress),
                "1",
                StringComparison.Ordinal);
            var lastRebuild = _meta.GetValueOrDefault(ContentGuardIndexConstants.MetaLastRebuildUtc);
            var lastSuccess = _meta.GetValueOrDefault(ContentGuardIndexConstants.MetaLastSuccessUtc);
            var initialized = !string.IsNullOrEmpty(lastRebuild) || !string.IsNullOrEmpty(lastSuccess);
            return Task.FromResult(new DependencyIndexDiagnostics
            {
                EdgeCount = edges,
                SourceCount = _bySource.Count,
                LastRebuildCompletedUtc = ParseMeta(ContentGuardIndexConstants.MetaLastRebuildUtc),
                LastSuccessfulIndexUtc = ParseMeta(ContentGuardIndexConstants.MetaLastSuccessUtc),
                SchemaVersion = _meta.GetValueOrDefault(ContentGuardIndexConstants.MetaSchemaVersion)
                    ?? ContentGuardIndexConstants.SchemaVersion,
                IsHealthy = string.IsNullOrEmpty(_meta.GetValueOrDefault(ContentGuardIndexConstants.MetaLastError))
                    && !rebuilding
                    && initialized,
                IsRebuilding = rebuilding,
                LastError = _meta.GetValueOrDefault(ContentGuardIndexConstants.MetaLastError),
                RebuildStartedUtc = ParseMeta(ContentGuardIndexConstants.MetaRebuildStartedUtc),
                RebuildProcessedSources = ParseInt(_meta.GetValueOrDefault(ContentGuardIndexConstants.MetaRebuildProcessedSources)),
                RebuildTotalSources = ParseInt(_meta.GetValueOrDefault(ContentGuardIndexConstants.MetaRebuildTotalSources)),
                RebuildLastProgressUtc = ParseMeta(ContentGuardIndexConstants.MetaRebuildLastProgressUtc),
            });
        }
    }

    public Task SetMetaAsync(string key, string? value, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (value is null)
            _meta.TryRemove(key, out _);
        else
            _meta[key] = value;
        return Task.CompletedTask;
    }

    private DateTimeOffset? ParseMeta(string key) =>
        _meta.TryGetValue(key, out var value) && DateTimeOffset.TryParse(value, out var dto) ? dto : null;

    private static int? ParseInt(string? value) =>
        int.TryParse(value, out var n) ? n : null;

    private static List<IndexedDependencyEdge> Deduplicate(IReadOnlyList<IndexedDependencyEdge> edges) =>
        edges
            .GroupBy(e => e.EdgeKey, StringComparer.Ordinal)
            .Select(g => g.First())
            .ToList();

    private static IOrderedEnumerable<IndexedDependencyEdge> OrderEdges(IEnumerable<IndexedDependencyEdge> edges) =>
        edges
            .OrderBy(e => e.SourceKey)
            .ThenBy(e => e.Culture ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(e => e.SourcePropertyAlias, StringComparer.Ordinal)
            .ThenBy(e => e.Path, StringComparer.Ordinal)
            .ThenBy(e => e.EdgeKey, StringComparer.Ordinal);
}
