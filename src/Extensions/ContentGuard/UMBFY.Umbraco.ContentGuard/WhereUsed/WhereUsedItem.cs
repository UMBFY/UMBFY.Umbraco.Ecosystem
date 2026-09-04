using UMBFY.Umbraco.ContentGuard.Dependencies.Model;

namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

public sealed record WhereUsedItem(
    Guid SourceKey,
    string SourceName,
    WhereUsedSourceKind SourceKind,
    string? ContentTypeAlias,
    string PropertyAlias,
    string? PropertyName,
    string DependencyPath,
    string DependencyPathDisplay,
    DependencyType DependencyType,
    string? Culture,
    string? Segment,
    WhereUsedSourceState PublishedState,
    bool CanNavigate);
