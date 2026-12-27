using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>A block in a package-owned Block Grid.</summary>
internal sealed record GridBlock(
    Guid ContentKey,
    Guid? SettingsKey,
    string Label,
    Guid GroupKey,
    bool AllowAtRoot,
    bool AllowInAreas,
    IReadOnlyList<GridArea> Areas,
    string EditorSize = "medium",
    string? Thumbnail = null);

/// <summary>An area of a layout block; an empty <see cref="Allowed"/> list allows every block.</summary>
internal sealed record GridArea(Guid Key, string Alias, int ColumnSpan, string CreateLabel, IReadOnlyCollection<Guid> Allowed);

/// <summary>
/// Builds the Umbraco Block Grid configuration of a package-owned grid (the page grid, the Footer Layout).
/// Every block is full width so the backoffice matches the website. Blocks and groups a site added itself are
/// kept, so reconciling on upgrade never removes an agency's own blocks.
/// </summary>
internal static class BlockGridConfigurationBuilder
{
    public static IDictionary<string, object> Build(
        IReadOnlyList<GridBlock> blocks,
        IReadOnlyList<(Guid Key, string Name)> groups,
        IDictionary<string, object>? existing,
        string createLabel)
    {
        HashSet<Guid> packageKeys = blocks.Select(b => b.ContentKey).ToHashSet();
        Dictionary<string, JsonObject> stored = ExistingArray(existing, "blocks").OfType<JsonObject>()
            .Where(b => b["contentElementTypeKey"]?.GetValue<string>() is not null)
            .GroupBy(b => b["contentElementTypeKey"]!.GetValue<string>(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        JsonArray blockNodes = [];
        foreach (GridBlock block in blocks)
        {
            blockNodes.Add(BuildBlock(block, stored.GetValueOrDefault(block.ContentKey.ToString()), packageKeys));
        }

        foreach (JsonObject custom in ExistingArray(existing, "blocks").OfType<JsonObject>().Where(b => !IsPackageBlock(b, packageKeys)))
        {
            blockNodes.Add(custom.DeepClone());
        }

        JsonArray groupNodes = [];
        foreach ((Guid key, string name) in groups)
        {
            groupNodes.Add(new JsonObject { ["key"] = key.ToString(), ["name"] = name });
        }

        foreach (JsonObject customGroup in ExistingArray(existing, "blockGroups").OfType<JsonObject>()
                     .Where(g => groups.All(p => !string.Equals(p.Key.ToString(), g["key"]?.GetValue<string>(), StringComparison.OrdinalIgnoreCase))))
        {
            groupNodes.Add(customGroup.DeepClone());
        }

        return new Dictionary<string, object>
        {
            ["blocks"] = blockNodes,
            ["blockGroups"] = groupNodes,
            ["gridColumns"] = 12,
            ["maxPropertyWidth"] = "100%",
            ["validationLimit"] = new JsonObject(),
            ["createLabel"] = createLabel,
        };
    }

    /// <summary>True when the stored configuration already matches (avoids rewriting on every boot).</summary>
    public static bool IsEquivalent(IDictionary<string, object>? existing, IDictionary<string, object> target)
    {
        if (existing is null)
        {
            return false;
        }

        foreach ((string key, object value) in target)
        {
            if (!existing.TryGetValue(key, out object? current) || !JsonNode.DeepEquals(ToNode(current), ToNode(value)))
            {
                return false;
            }
        }

        return true;
    }

    private static JsonObject BuildBlock(GridBlock block, JsonObject? stored, HashSet<Guid> packageKeys)
    {
        JsonObject node = new()
        {
            ["contentElementTypeKey"] = block.ContentKey.ToString(),
            ["label"] = block.Label,
            ["groupKey"] = block.GroupKey.ToString(),
            ["allowAtRoot"] = block.AllowAtRoot,
            ["allowInAreas"] = block.AllowInAreas,
            ["columnSpanOptions"] = new JsonArray(new JsonObject { ["columnSpan"] = 12 }),
            ["rowMinSpan"] = 1,
            ["rowMaxSpan"] = 1,
            ["editorSize"] = block.EditorSize,
            ["forceHideContentEditorInOverlay"] = false,
        };

        BlockThumbnails.Apply(node, block.Thumbnail, stored);

        if (block.SettingsKey is Guid settings)
        {
            node["settingsElementTypeKey"] = settings.ToString();
        }

        JsonArray areas = [];
        foreach (GridArea area in block.Areas)
        {
            JsonArray allowance = [];
            foreach (Guid key in area.Allowed)
            {
                allowance.Add(new JsonObject { ["elementTypeKey"] = key.ToString() });
            }

            // A restricted area keeps the blocks a site allowed in it itself (e.g. an agency's own footer block).
            if (area.Allowed.Count > 0)
            {
                foreach (JsonObject own in StoredAllowance(stored, area.Key).Where(a => !IsPackageKey(a, packageKeys)))
                {
                    allowance.Add(own.DeepClone());
                }
            }

            areas.Add(new JsonObject
            {
                ["key"] = area.Key.ToString(),
                ["alias"] = area.Alias,
                ["columnSpan"] = area.ColumnSpan,
                ["rowSpan"] = 1,
                ["minAllowed"] = 0,
                ["createLabel"] = area.CreateLabel,
                ["specifiedAllowance"] = allowance,
            });
        }

        node["areaGridColumns"] = 12;
        node["areas"] = areas;
        return node;
    }

    private static IEnumerable<JsonObject> StoredAllowance(JsonObject? stored, Guid areaKey) =>
        (stored?["areas"] as JsonArray ?? []).OfType<JsonObject>()
            .Where(a => Guid.TryParse(a["key"]?.GetValue<string>(), out Guid key) && key == areaKey)
            .SelectMany(a => (a["specifiedAllowance"] as JsonArray ?? []).OfType<JsonObject>());

    private static bool IsPackageKey(JsonObject allowance, HashSet<Guid> packageKeys) =>
        !Guid.TryParse(allowance["elementTypeKey"]?.GetValue<string>(), out Guid key) || packageKeys.Contains(key);

    private static bool IsPackageBlock(JsonObject block, HashSet<Guid> packageKeys)
    {
        string? key = block["contentElementTypeKey"]?.GetValue<string>();
        return Guid.TryParse(key, out Guid parsed) && packageKeys.Contains(parsed);
    }

    private static JsonArray ExistingArray(IDictionary<string, object>? existing, string key) =>
        existing is not null && existing.TryGetValue(key, out object? value) && ToNode(value) is JsonArray array
            ? array
            : [];

    private static JsonNode? ToNode(object? value) => value switch
    {
        null => null,
        JsonNode node => JsonNode.Parse(node.ToJsonString()),
        JsonElement element => JsonNode.Parse(element.GetRawText()),
        string s when s.Length > 0 && (s[0] == '[' || s[0] == '{') => SafeParse(s),
        _ => JsonSerializer.SerializeToNode(value),
    };

    private static JsonNode? SafeParse(string json)
    {
        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return JsonValue.Create(json);
        }
    }
}
