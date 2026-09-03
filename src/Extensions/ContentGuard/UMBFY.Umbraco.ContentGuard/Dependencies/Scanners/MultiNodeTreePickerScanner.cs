using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

public sealed class MultiNodeTreePickerScanner : IContentDependencyScanner
{
    public string Alias => "UMBFY.ContentGuard.MultiNodeTreePicker";

    public bool CanScan(string propertyEditorAlias) =>
        propertyEditorAlias == Constants.PropertyEditors.Aliases.MultiNodeTreePicker;

    public IReadOnlyList<ContentDependency> Scan(PropertyScanContext context)
    {
        var keys = ParseKeys(context.Value);
        if (keys.Count == 0)
            return [];

        var results = new List<ContentDependency>(keys.Count);
        for (var i = 0; i < keys.Count; i++)
        {
            var path = context.CurrentPath.Append(new DependencyPathSegment("item", Index: i));
            results.Add(new ContentDependency(
                new DependencySource(context.ContentKey, context.PropertyAlias, context.Culture, context.Segment),
                new DependencyTarget(keys[i], DependencyTargetKind.Content),
                DependencyType.ContentReference,
                path,
                Alias));
        }
        return results;
    }

    private static List<Guid> ParseKeys(object? value)
    {
        var keys = new List<Guid>();
        switch (value)
        {
            case string csv:
                foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (Guid.TryParse(part, out var g))
                        keys.Add(g);
                    else if (UdiParser.TryParse(part, out var udi) && udi is GuidUdi guidUdi)
                        keys.Add(guidUdi.Guid);
                }
                break;
            case IEnumerable<object> items:
                foreach (var item in items)
                {
                    if (item is Guid g)
                        keys.Add(g);
                    else if (item is string s && Guid.TryParse(s, out var pg))
                        keys.Add(pg);
                    else if (item is Udi udi && udi is GuidUdi guidUdi)
                        keys.Add(guidUdi.Guid);
                }
                break;
        }
        return keys;
    }
}
