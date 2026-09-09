using System.Text.Json;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;

public static class BlockJsonParser
{
    /// <summary>
    /// Parses Umbraco's block value JSON format (shared between BlockList and BlockGrid).
    /// Supports:
    /// - Legacy flat contentData items (contentTypeAlias + property keys on the item)
    /// - Modern Umbraco 14+/17+ items (contentTypeKey + values[{ alias, editorAlias, value, culture, segment }])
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
            if (item.ValueKind != JsonValueKind.Object)
            {
                index++;
                continue;
            }

            var hasValuesArray = item.TryGetProperty("values", out var valuesArray)
                && valuesArray.ValueKind == JsonValueKind.Array;
            var contentTypeAlias = GetStringProperty(item, "contentTypeAlias");

            // Legacy requires contentTypeAlias; modern format can rely on embedded editorAlias.
            if (contentTypeAlias is null && !hasValuesArray)
            {
                index++;
                continue;
            }

            contentTypeAlias ??= "block";
            var elementPath = basePath.Append(new DependencyPathSegment(contentTypeAlias, Index: index));

            IReadOnlyDictionary<string, object?> propertyValues;
            IReadOnlyDictionary<string, string>? editorAliases = null;

            if (hasValuesArray)
            {
                (propertyValues, editorAliases) = ExtractModernPropertyValues(valuesArray);
            }
            else
            {
                propertyValues = ExtractLegacyPropertyValues(item);
            }

            if (propertyValues.Count > 0)
            {
                elements.Add(new NestedElement(
                    contentTypeAlias,
                    propertyValues,
                    elementPath,
                    editorAliases));
            }

            index++;
        }
    }

    private static (IReadOnlyDictionary<string, object?> Values, IReadOnlyDictionary<string, string> Editors)
        ExtractModernPropertyValues(JsonElement valuesArray)
    {
        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var cultures = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var editors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var valueItem in valuesArray.EnumerateArray())
        {
            if (valueItem.ValueKind != JsonValueKind.Object)
                continue;

            var alias = GetStringProperty(valueItem, "alias");
            if (string.IsNullOrWhiteSpace(alias))
                continue;

            var editorAlias = GetStringProperty(valueItem, "editorAlias");
            if (!string.IsNullOrWhiteSpace(editorAlias))
                editors[alias] = editorAlias!;

            var culture = GetStringProperty(valueItem, "culture");
            var converted = ConvertJsonValue(
                valueItem.TryGetProperty("value", out var valueProp) ? valueProp : default);

            if (!values.ContainsKey(alias))
            {
                values[alias] = converted;
                cultures[alias] = culture;
                continue;
            }

            // Prefer invariant (null culture) when the same alias appears for multiple cultures.
            if (culture is null && cultures.TryGetValue(alias, out var existingCulture) && existingCulture is not null)
            {
                values[alias] = converted;
                cultures[alias] = null;
            }
        }

        return (values, editors);
    }

    private static Dictionary<string, object?> ExtractLegacyPropertyValues(JsonElement item)
    {
        var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var skipKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "contentTypeKey", "contentTypeAlias", "key", "udi",
            "settingsContentTypeKey", "settingsContentTypeAlias", "values"
        };

        foreach (var prop in item.EnumerateObject())
        {
            if (skipKeys.Contains(prop.Name))
                continue;

            values[prop.Name] = ConvertJsonValue(prop.Value);
        }

        return values;
    }

    private static object? ConvertJsonValue(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.Null => null,
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True or JsonValueKind.False => value.GetBoolean(),
            // Nested editors (pickers, RTE, blocks) need their raw JSON for child scanners.
            _ => value.GetRawText(),
        };

    private static string? GetStringProperty(JsonElement element, string name) =>
        element.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;
}
