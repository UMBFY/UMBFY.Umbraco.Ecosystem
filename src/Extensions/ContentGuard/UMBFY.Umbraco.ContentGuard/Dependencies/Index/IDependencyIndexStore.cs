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

    Task<IReadOnlyList<IndexedDependencyEdge>> GetByTargetAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Batch reverse lookup for multiple targets. Used by bounded impact traversal.
    /// </summary>
    Task<IReadOnlyList<IndexedDependencyEdge>> GetByTargetsAsync(
        IReadOnlyCollection<Guid> targetKeys,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IndexedDependencyEdge>> GetBySourceAsync(
        Guid sourceKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Batch forward lookup for multiple sources. Used by bounded impact traversal.
    /// </summary>
    Task<IReadOnlyList<IndexedDependencyEdge>> GetBySourcesAsync(
        IReadOnlyCollection<Guid> sourceKeys,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Paged reverse lookup by target. When <paramref name="sourceKeys"/> is provided,
    /// only edges from those sources are counted and returned.
    /// </summary>
    Task<PagedDependencyEdges> GetByTargetPagedAsync(
        Guid targetKey,
        int skip,
        int take,
        IReadOnlyCollection<Guid>? sourceKeys = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetDistinctSourceKeysByTargetAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Paged forward scan of all indexed edges in deterministic order.
    /// Used by Content Health; does not scan Umbraco content repositories.
    /// </summary>
    Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default);

    Task SetMetaAsync(string key, string? value, CancellationToken cancellationToken = default);
}
