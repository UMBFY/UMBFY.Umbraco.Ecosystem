using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.References;

public sealed record PropertyReferenceContext(
    Guid SourceKey,
    string SourceKind,
    string PropertyAlias,
    string? PropertyEditorAlias,
    object? RawValue,
    object? PropertyConfiguration,
    string? Culture,
    string? Segment,
    DependencyPath Path)
{
    public static PropertyReferenceContext From(PropertyScanContext context, string sourceKind = "content") =>
        new(
            context.ContentKey,
            sourceKind,
            context.PropertyAlias,
            context.PropertyEditorAlias,
            context.Value,
            null,
            context.Culture,
            context.Segment,
            context.CurrentPath);
}
