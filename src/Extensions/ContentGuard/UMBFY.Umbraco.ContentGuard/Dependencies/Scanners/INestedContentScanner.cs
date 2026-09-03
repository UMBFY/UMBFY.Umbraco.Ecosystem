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
        DependencyPath path)
    {
        ContentTypeAlias = contentTypeAlias;
        PropertyValues = propertyValues;
        Path = path;
    }

    public string ContentTypeAlias { get; }
    public IReadOnlyDictionary<string, object?> PropertyValues { get; }
    public DependencyPath Path { get; }
}
