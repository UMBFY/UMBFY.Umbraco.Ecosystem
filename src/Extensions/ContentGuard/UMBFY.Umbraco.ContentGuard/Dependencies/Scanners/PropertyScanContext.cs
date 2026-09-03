using UMBFY.Umbraco.ContentGuard.Dependencies.Model;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

public sealed class PropertyScanContext
{
    public PropertyScanContext(
        Guid contentKey,
        string propertyAlias,
        string propertyEditorAlias,
        object? value,
        string? culture,
        string? segment,
        DependencyPath currentPath)
    {
        ContentKey = contentKey;
        PropertyAlias = propertyAlias;
        PropertyEditorAlias = propertyEditorAlias;
        Value = value;
        Culture = culture;
        Segment = segment;
        CurrentPath = currentPath;
    }

    public Guid ContentKey { get; }
    public string PropertyAlias { get; }
    public string PropertyEditorAlias { get; }
    public object? Value { get; }
    public string? Culture { get; }
    public string? Segment { get; }
    public DependencyPath CurrentPath { get; }
}
