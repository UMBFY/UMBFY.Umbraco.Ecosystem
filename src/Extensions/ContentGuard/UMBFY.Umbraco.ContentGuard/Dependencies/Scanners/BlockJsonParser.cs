using System.Text.Json;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

internal static class BlockJsonParser
{
    /// <summary>
    /// Parses Umbraco's block value JSON format (shared between BlockList and BlockGrid).
    /// The format has "contentData" and optionally "settingsData" arrays, each containing
    /// objects with "contentTypeKey", "key", and property values.
    /// Layout information maps these via udi/contentUdi/key references.
    /// </summary>
    public static IReadOnlyList<NestedElement> ParseBlockValue(string json, DependencyPath basePath)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return [];
        }

        using (doc)
        {
            var elements = new List<NestedElement>();
            ParseDataArray(doc.RootElement, "contentData", basePath, elements);
            ParseDataArray(doc.RootElement, "settingsData", basePath.Append("settings"), elements);
            return elements;
        }
    }

    private static void ParseDataArray(
        JsonElement root,
        string arrayName,
        DependencyPath basePath,
        List<NestedElement> elements)
    {
        if (!root.TryGetProperty(arrayName, out var dataArray) ||
            dataArray.ValueKind != JsonValueKind.Array)
            return;

        var index = 0;
        foreach (var item in dataArray.EnumerateArray())
        {
            var contentTypeAlias = GetStringProperty(item, "contentTypeAlias");
            if (contentTypeAlias is null)
            {
                index++;
                continue;
            }

            var elementPath = basePath.Append(new DependencyPathSegment(contentTypeAlias, index: index));
            var propertyValues = ExtractPropertyValues(item);

            if (propertyValues.Count > 0)
                elements.Add(new NestedElement(contentTypeAlias, propertyValues, elementPath));

            index++;
        }
    }

    private static Dictionary<string, object?> ExtractPropertyValues(JsonElement item)
    {
        var values = new Dictionary<string, object?>();
        var skipKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "contentTypeKey", "contentTypeAlias", "key", "udi",
            "settingsContentTypeKey", "settingsContentTypeAlias"
        };

        foreach (var prop in item.EnumerateObject())
        {
            if (skipKeys.Contains(prop.Name))
                continue;

            values[prop.Name] = prop.Value.ValueKind switch
            {
                JsonValueKind.String => prop.Value.GetString(),
                JsonValueKind.Number => prop.Value.GetRawText(),
                JsonValueKind.True or JsonValueKind.False => prop.Value.GetBoolean(),
                JsonValueKind.Null => null,
                _ => prop.Value.GetRawText(),
            };
        }
        return values;
    }

    private static string? GetStringProperty(JsonElement element, string name) =>
        element.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;
}
