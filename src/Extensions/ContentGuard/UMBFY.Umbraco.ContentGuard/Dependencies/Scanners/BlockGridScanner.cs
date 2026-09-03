using System.Text.Json;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

public sealed class BlockGridScanner : INestedContentScanner
{
    public string Alias => "UMBFY.ContentGuard.BlockGrid";

    public bool CanScan(string propertyEditorAlias) =>
        propertyEditorAlias == Constants.PropertyEditors.Aliases.BlockGrid;

    public IReadOnlyList<ContentDependency> Scan(PropertyScanContext context) => [];

    public IReadOnlyList<NestedElement> ExtractElements(PropertyScanContext context)
    {
        if (context.Value is not string json || string.IsNullOrWhiteSpace(json))
            return [];

        return BlockJsonParser.ParseBlockValue(json, context.CurrentPath);
    }
}
