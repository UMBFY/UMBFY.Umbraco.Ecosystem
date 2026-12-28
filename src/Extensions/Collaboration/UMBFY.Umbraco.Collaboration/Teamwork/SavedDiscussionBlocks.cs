using System.Text.Json;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

/// <summary>Read the native saved Block Grid/List graph without returning authored values.</summary>
internal static class SavedDiscussionBlocks
{
    public const string Grid = "Umbraco.BlockGrid";
    public const string List = "Umbraco.BlockList";
    private const int MaxBlocks = 1000;
    private const int MaxJsonLength = 2_000_000;

    internal sealed record Entry(Guid Key, Guid TypeKey, string Position, bool InvariantExposure, bool CultureExposure);

    public static bool Supports(string editorAlias) => editorAlias is Grid or List;

    public static IReadOnlyList<Entry> Read(string? json, string editorAlias, string? culture)
    {
        if (!Supports(editorAlias) || string.IsNullOrWhiteSpace(json) || json.Length > MaxJsonLength) return [];
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (!Property(root, "layout", JsonValueKind.Object, out JsonElement layout) ||
                !Property(layout, editorAlias, JsonValueKind.Array, out JsonElement items) ||
                !Property(root, "contentData", JsonValueKind.Array, out JsonElement content) ||
                !Property(root, "expose", JsonValueKind.Array, out JsonElement expose) ||
                content.GetArrayLength() > MaxBlocks || expose.GetArrayLength() > MaxBlocks * 10)
                return [];

            Dictionary<Guid, Guid> types = [];
            foreach (JsonElement block in content.EnumerateArray())
            {
                if (!Key(block, "key", out Guid key) || !Key(block, "contentTypeKey", out Guid type) ||
                    !types.TryAdd(key, type)) return [];
            }

            HashSet<Guid> invariant = [], variant = [];
            foreach (JsonElement exposure in expose.EnumerateArray())
            {
                if (!Key(exposure, "contentKey", out Guid key) || !types.ContainsKey(key) ||
                    !NullableString(exposure, "segment", out string? segment) ||
                    !NullableString(exposure, "culture", out string? language)) return [];
                if (segment is not null) continue;
                if (language is null) invariant.Add(key);
                else if (culture is not null && string.Equals(culture, language, StringComparison.OrdinalIgnoreCase))
                    variant.Add(key);
            }

            List<Entry> entries = [];
            HashSet<Guid> seen = [];
            return Walk(items, string.Empty, 0, true) ? entries : [];

            bool Walk(JsonElement nodes, string parent, int depth, bool parentVisible)
            {
                if (depth > 12) return false;
                int index = 0;
                foreach (JsonElement node in nodes.EnumerateArray())
                {
                    string position = parent + (++index).ToString(System.Globalization.CultureInfo.InvariantCulture);
                    if (seen.Count >= MaxBlocks || !Key(node, "contentKey", out Guid key) ||
                        !types.TryGetValue(key, out Guid type) || !seen.Add(key)) return false;
                    // Unexposed data stays out of the picker, even if a layout still references it.
                    bool visible = parentVisible && (invariant.Contains(key) || variant.Contains(key));
                    if (visible)
                        entries.Add(new(key, type, position, invariant.Contains(key), variant.Contains(key)));
                    if (editorAlias != Grid || !node.TryGetProperty("areas", out JsonElement areas)) continue;
                    if (areas.ValueKind != JsonValueKind.Array || areas.GetArrayLength() > MaxBlocks) return false;
                    int areaIndex = 0;
                    foreach (JsonElement area in areas.EnumerateArray())
                    {
                        string areaPosition = position + "." + (++areaIndex).ToString(System.Globalization.CultureInfo.InvariantCulture) + ".";
                        if (!Property(area, "items", JsonValueKind.Array, out JsonElement children) ||
                            !Walk(children, areaPosition, depth + 1, visible)) return false;
                    }
                }
                return true;
            }
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool Property(JsonElement value, string name, JsonValueKind kind, out JsonElement property)
    {
        property = default;
        return value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out property) && property.ValueKind == kind;
    }

    private static bool Key(JsonElement value, string name, out Guid key)
    {
        key = Guid.Empty;
        return Property(value, name, JsonValueKind.String, out JsonElement property) &&
            property.TryGetGuid(out key) && key != Guid.Empty;
    }

    private static bool NullableString(JsonElement value, string name, out string? result)
    {
        result = null;
        if (value.ValueKind != JsonValueKind.Object) return false;
        if (!value.TryGetProperty(name, out JsonElement property) || property.ValueKind == JsonValueKind.Null) return true;
        if (property.ValueKind != JsonValueKind.String) return false;
        result = property.GetString();
        return true;
    }
}
