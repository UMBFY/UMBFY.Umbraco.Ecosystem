namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Low-level durable store for dependency edges. Implementations must be multi-node safe.
/// </summary>
public interface IDependencyIndexStore
{
    Task ReplaceSourceEdgesAsync(
        Guid sourceKey,
        IReadOnlyList<IndexedDependencyEdge> edges,
        CancellationToken cancellationToken = default);

    Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default);

    Task RemoveSourcesNotInAsync(
        IReadOnlyCollection<Guid> liveSourceKeys,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IndexedDependencyEdge>> GetBySourceAsync(
        Guid sourceKey,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IndexedDependencyEdge>> GetByTargetAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default);

    Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default);

    Task SetMetaAsync(string key, string? value, CancellationToken cancellationToken = default);
}
