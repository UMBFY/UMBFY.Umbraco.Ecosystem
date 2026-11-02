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
            case string json when json.TrimStart().StartsWith('['):
                try
                {
                    using var doc = JsonDocument.Parse(json);
                    TryAddFromArray(doc.RootElement, keys);
                }
                catch (JsonException)
                {
                    // Malformed Media Picker JSON must not fabricate edges.
                }
                break;

            case string single when Guid.TryParse(single, out var g):
                keys.Add(g);
                break;

            case JsonElement element when element.ValueKind == JsonValueKind.Array:
                TryAddFromArray(element, keys);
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

    private static void TryAddFromArray(JsonElement array, List<Guid> keys)
    {
        foreach (var element in array.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
                continue;

            if (TryGetGuidProperty(element, "mediaKey", out var mediaKey)
                || TryGetGuidProperty(element, "key", out mediaKey))
            {
                keys.Add(mediaKey);
            }
        }
    }

    private static bool TryGetGuidProperty(JsonElement element, string name, out Guid key)
    {
        key = Guid.Empty;
        if (!element.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.String)
            return false;

        var value = prop.GetString();
        return !string.IsNullOrWhiteSpace(value)
            && Guid.TryParse(value, out key)
            && key != Guid.Empty;
    }
}
