namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Deterministically ordered page of dependency edges for a target.
/// Ordering: sourceKey, culture, sourcePropertyAlias, path, edgeKey.
/// </summary>
public sealed class PagedDependencyEdges
{
    public required IReadOnlyList<IndexedDependencyEdge> Items { get; init; }
    public required int Total { get; init; }
    public required int Skip { get; init; }
    public required int Take { get; init; }
}
