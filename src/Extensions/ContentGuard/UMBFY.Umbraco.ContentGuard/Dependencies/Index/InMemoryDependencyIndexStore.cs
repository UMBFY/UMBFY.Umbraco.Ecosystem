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
                _bySource.Values.SelectMany(v => v).Where(e => e.TargetKey == targetKey).ToList());
        }
    }

    public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var edges = _bySource.Values.Sum(v => v.Count);
            return Task.FromResult(new DependencyIndexDiagnostics
            {
                EdgeCount = edges,
                SourceCount = _bySource.Count,
                LastRebuildCompletedUtc = ParseMeta(ContentGuardIndexConstants.MetaLastRebuildUtc),
                LastSuccessfulIndexUtc = ParseMeta(ContentGuardIndexConstants.MetaLastSuccessUtc),
                SchemaVersion = _meta.GetValueOrDefault(ContentGuardIndexConstants.MetaSchemaVersion)
                    ?? ContentGuardIndexConstants.SchemaVersion,
                IsHealthy = string.IsNullOrEmpty(_meta.GetValueOrDefault(ContentGuardIndexConstants.MetaLastError)),
                LastError = _meta.GetValueOrDefault(ContentGuardIndexConstants.MetaLastError),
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

    private static List<IndexedDependencyEdge> Deduplicate(IReadOnlyList<IndexedDependencyEdge> edges) =>
        edges
            .GroupBy(e => e.EdgeKey, StringComparer.Ordinal)
            .Select(g => g.First())
            .ToList();
}
