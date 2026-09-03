using UMBFY.Umbraco.ContentGuard.Dependencies.Model;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// A durable projection of a single discovered dependency edge.
/// Does not store content objects, property values, or display names.
/// </summary>
public sealed record IndexedDependencyEdge(
    Guid SourceKey,
    string SourcePropertyAlias,
    string? Culture,
    string? Segment,
    Guid TargetKey,
    DependencyTargetKind TargetKind,
    DependencyType DependencyType,
    string Path,
    string ScannerAlias,
    string EdgeKey,
    DateTimeOffset IndexedUtc)
{
    public static IndexedDependencyEdge From(ContentDependency dependency, DateTimeOffset indexedUtc)
    {
        var path = dependency.Path.ToString();
        var edgeKey = DependencyEdgeIdentity.Compute(
            dependency.Source.ContentKey,
            dependency.Source.PropertyAlias,
            dependency.Source.Culture,
            dependency.Source.Segment,
            path,
            dependency.Target.Key,
            dependency.Target.Kind,
            dependency.Type);

        return new IndexedDependencyEdge(
            dependency.Source.ContentKey,
            dependency.Source.PropertyAlias,
            dependency.Source.Culture,
            dependency.Source.Segment,
            dependency.Target.Key,
            dependency.Target.Kind,
            dependency.Type,
            path,
            dependency.ScannerAlias,
            edgeKey,
            indexedUtc);
    }
}
