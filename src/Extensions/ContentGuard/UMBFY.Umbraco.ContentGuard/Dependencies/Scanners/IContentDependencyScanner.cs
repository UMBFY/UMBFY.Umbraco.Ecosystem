using UMBFY.Umbraco.ContentGuard.Dependencies.Model;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

public interface IContentDependencyScanner
{
    string Alias { get; }

    bool CanScan(string propertyEditorAlias);

    IReadOnlyList<ContentDependency> Scan(PropertyScanContext context);
}
