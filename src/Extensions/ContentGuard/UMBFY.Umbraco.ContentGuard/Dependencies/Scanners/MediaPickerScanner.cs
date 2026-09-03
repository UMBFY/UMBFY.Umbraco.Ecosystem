using System.Text.Json;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

public sealed class MediaPickerScanner : IContentDependencyScanner
{
    public string Alias => "UMBFY.ContentGuard.MediaPicker";

    public bool CanScan(string propertyEditorAlias) =>
        propertyEditorAlias == Constants.PropertyEditors.Aliases.MediaPicker3;

    public IReadOnlyList<ContentDependency> Scan(PropertyScanContext context)
    {
        var items = ParseMediaItems(context.Value);
        if (items.Count == 0)
            return [];

        var results = new List<ContentDependency>(items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var path = context.CurrentPath.Append(new DependencyPathSegment("item", Index: i));
            results.Add(new ContentDependency(
                new DependencySource(context.ContentKey, context.PropertyAlias, context.Culture, context.Segment),
                new DependencyTarget(items[i], DependencyTargetKind.Media),
                DependencyType.MediaReference,
                path,
                Alias));
        }
        return results;
    }

    private static List<Guid> ParseMediaItems(object? value)
    {
        var keys = new List<Guid>();
        switch (value)
        {
            case string json when json.StartsWith('['):
                try
                {
                    using var doc = JsonDocument.Parse(json);
                    foreach (var element in doc.RootElement.EnumerateArray())
                    {
                        if (element.TryGetProperty("mediaKey", out var keyProp) &&
                            keyProp.ValueKind == JsonValueKind.String &&
                            Guid.TryParse(keyProp.GetString(), out var g))
                        {
                            keys.Add(g);
                        }
                        else if (element.TryGetProperty("key", out var kProp) &&
                                 kProp.ValueKind == JsonValueKind.String &&
                                 Guid.TryParse(kProp.GetString(), out var g2))
                        {
                            keys.Add(g2);
                        }
                    }
                }
                catch (JsonException) { }
                break;

            case string single when Guid.TryParse(single, out var g):
                keys.Add(g);
                break;

            case IEnumerable<object> items:
                foreach (var item in items)
                {
                    if (item is Guid g2)
                        keys.Add(g2);
                    else if (item is string s && Guid.TryParse(s, out var pg))
                        keys.Add(pg);
                }
                break;
        }
        return keys;
    }
}
