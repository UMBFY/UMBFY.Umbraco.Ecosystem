using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Durable projection of CG-01 discovered dependencies.
/// Umbraco content remains the source of truth; this index is rebuildable.
/// </summary>
public interface IDependencyIndex
{
    Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(
        Guid sourceKey,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromManyAsync(
        IReadOnlyCollection<Guid> sourceKeys,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfManyAsync(
        IReadOnlyCollection<Guid> targetKeys,
        CancellationToken cancellationToken = default);

    Task<PagedDependencyEdges> GetDependentsOfPagedAsync(
        Guid targetKey,
        int skip,
        int take,
        IReadOnlyCollection<Guid>? sourceKeys = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetDistinctDependentSourceKeysAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Paged forward scan of indexed edges for Content Health. Index-only; no content tree scan.
    /// </summary>
    Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<DependencyIndexUpdateResult> IndexSourceAsync(
        IContentBase content,
        CancellationToken cancellationToken = default);

    Task<DependencyIndexUpdateResult> IndexSourceAsync(
        DependencyScanRequest request,
        CancellationToken cancellationToken = default);

    Task<DependencyIndexUpdateResult> ReplaceSourceDependenciesAsync(
        Guid sourceKey,
        IReadOnlyList<IndexedDependencyEdge> edges,
        CancellationToken cancellationToken = default);

    Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default);

    Task<DependencyIndexRebuildResult> RebuildAsync(
        CancellationToken cancellationToken = default);

    Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(
        CancellationToken cancellationToken = default);
}
