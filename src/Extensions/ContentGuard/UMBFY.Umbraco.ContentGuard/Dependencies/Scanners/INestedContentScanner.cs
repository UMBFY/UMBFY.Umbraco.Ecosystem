using UMBFY.Umbraco.ContentGuard.Dependencies.Model;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

public interface INestedContentScanner : IContentDependencyScanner
{
    IReadOnlyList<NestedElement> ExtractElements(PropertyScanContext context);
}

public sealed class NestedElement
{
    public NestedElement(
        string contentTypeAlias,
        IReadOnlyDictionary<string, object?> propertyValues,
        DependencyPath path,
        IReadOnlyDictionary<string, string>? propertyEditorAliases = null)
    {
        ContentTypeAlias = contentTypeAlias;
        PropertyValues = propertyValues;
        Path = path;
        PropertyEditorAliases = propertyEditorAliases
            ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public string ContentTypeAlias { get; }
    public IReadOnlyDictionary<string, object?> PropertyValues { get; }
    public DependencyPath Path { get; }

    /// <summary>
    /// Optional editor aliases embedded in modern block <c>values[]</c> entries.
    /// When present, nested traversal prefers these over schema lookup by content type alias.
    /// </summary>
    public IReadOnlyDictionary<string, string> PropertyEditorAliases { get; }
}
