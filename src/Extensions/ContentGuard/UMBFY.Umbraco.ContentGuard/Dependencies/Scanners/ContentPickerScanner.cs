using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

public sealed class ContentPickerScanner : IContentDependencyScanner
{
    public string Alias => "UMBFY.ContentGuard.ContentPicker";

    public bool CanScan(string propertyEditorAlias) =>
        propertyEditorAlias == Constants.PropertyEditors.Aliases.ContentPicker;

    public IReadOnlyList<ContentDependency> Scan(PropertyScanContext context)
    {
        var key = ParseGuid(context.Value);
        if (key is null)
            return [];

        return [CreateDependency(context, key.Value)];
    }

    private static ContentDependency CreateDependency(PropertyScanContext context, Guid targetKey) =>
        new(
            new DependencySource(context.ContentKey, context.PropertyAlias, context.Culture, context.Segment),
            new DependencyTarget(targetKey, DependencyTargetKind.Content),
            DependencyType.ContentReference,
            context.CurrentPath,
            "UMBFY.ContentGuard.ContentPicker");

    private static Guid? ParseGuid(object? value) => value switch
    {
        Guid g => g,
        string s when Guid.TryParse(s, out var g) => g,
        string s when UdiParser.TryParse(s, out var udi) && udi is GuidUdi guidUdi => guidUdi.Guid,
        Udi udi => (udi as GuidUdi)?.Guid,
        _ => null,
    };
}
