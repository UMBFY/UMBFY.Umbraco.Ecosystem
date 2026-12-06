using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.PropertyRules.Validation;

/// <summary>One element instance inside a Block List or Block Grid value.</summary>
public sealed record BlockElement
{
    /// <summary>The block instance's own key. Distinguishes two blocks of the same type.</summary>
    public required Guid Key { get; init; }

    /// <summary>The Element Type this instance is.</summary>
    public required Guid ContentTypeKey { get; init; }

    /// <summary>Values of this instance, keyed by alias then by culture, then segment.</summary>
    public required JsonArray Values { get; init; }

    /// <summary>The matching settings instance, when the block has a settings type.</summary>
    public BlockElement? Settings { get; init; }

    /// <summary>Zero-based position among the blocks in its property, for addressing in messages.</summary>
    public int Index { get; init; }
}

/// <summary>
/// Reads Block List and Block Grid property values.
/// <para>
/// Block editors store a <c>layout</c> plus flat <c>contentData</c> and <c>settingsData</c>
/// arrays, with <c>settingsKey</c> on the layout entry pairing the two. Nesting happens
/// inside a block's own property values rather than in the layout, so recursion walks
/// values, not layout.
/// </para>
/// <para>
/// Reading the raw JSON, rather than going through the published content cache, is
/// deliberate: validation runs on the <em>unpublished</em> content being saved, which the
/// cache has not seen yet.
/// </para>
/// </summary>
public static class BlockValueReader
{
    /// <summary>
    /// Returns the block instances held by a property value, or an empty list when the value
    /// is not a block editor value.
    /// </summary>
    public static IReadOnlyList<BlockElement> Read(object? rawValue)
    {
        JsonObject? root = AsObject(rawValue);
        if (root is null)
        {
            return Array.Empty<BlockElement>();
        }

        if (root["contentData"] is not JsonArray contentData)
        {
            return Array.Empty<BlockElement>();
        }

        Dictionary<Guid, BlockElement> settings = ReadSettings(root);
        Dictionary<Guid, Guid> settingsKeyByContentKey = ReadLayoutPairs(root);

        var elements = new List<BlockElement>();
        int index = 0;

        foreach (JsonNode? node in contentData)
        {
            if (node is not JsonObject block)
            {
                continue;
            }

            if (!TryGuid(block, "key", out Guid key)
                || !TryGuid(block, "contentTypeKey", out Guid contentTypeKey))
            {
                continue;
            }

            BlockElement? blockSettings = null;
            if (settingsKeyByContentKey.TryGetValue(key, out Guid settingsKey)
                && settings.TryGetValue(settingsKey, out BlockElement? resolved))
            {
                blockSettings = resolved;
            }

            elements.Add(new BlockElement
            {
                Key = key,
                ContentTypeKey = contentTypeKey,
                Values = block["values"] as JsonArray ?? [],
                Settings = blockSettings,
                Index = index++,
            });
        }

        return elements;
    }

    /// <summary>
    /// Reads a value out of a block's <c>values</c> array for an alias and variant.
    /// <para>
    /// A block value row carries its own culture and segment. An invariant row (both null)
    /// is returned when no row matches the requested culture, which mirrors how Umbraco
    /// resolves an invariant property inside a variant document.
    /// </para>
    /// </summary>
    public static object? ReadValue(JsonArray values, string alias, string? culture, string? segment)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(alias);

        JsonNode? invariant = null;

        foreach (JsonNode? node in values)
        {
            if (node is not JsonObject row)
            {
                continue;
            }

            if (!string.Equals(Text(row, "alias"), alias, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string? rowCulture = Text(row, "culture");
            string? rowSegment = Text(row, "segment");

            if (string.Equals(rowCulture, culture, StringComparison.OrdinalIgnoreCase)
                && string.Equals(rowSegment, segment, StringComparison.OrdinalIgnoreCase))
            {
                return row["value"];
            }

            if (rowCulture is null && rowSegment is null)
            {
                invariant = row["value"];
            }
        }

        return invariant;
    }

    private static Dictionary<Guid, BlockElement> ReadSettings(JsonObject root)
    {
        var settings = new Dictionary<Guid, BlockElement>();

        if (root["settingsData"] is not JsonArray settingsData)
        {
            return settings;
        }

        int index = 0;
        foreach (JsonNode? node in settingsData)
        {
            if (node is not JsonObject block
                || !TryGuid(block, "key", out Guid key)
                || !TryGuid(block, "contentTypeKey", out Guid contentTypeKey))
            {
                continue;
            }

            settings[key] = new BlockElement
            {
                Key = key,
                ContentTypeKey = contentTypeKey,
                Values = block["values"] as JsonArray ?? [],
                Index = index++,
            };
        }

        return settings;
    }

    /// <summary>
    /// Maps each block's content key to its settings key, from the layout.
    /// <para>
    /// Block Grid nests layout entries in <c>areas</c>, so the walk is recursive. Both
    /// editors keep their layout under a single property of the <c>layout</c> object named
    /// after the editor alias, so the walk reads whatever is there rather than hard-coding
    /// either name.
    /// </para>
    /// </summary>
    private static Dictionary<Guid, Guid> ReadLayoutPairs(JsonObject root)
    {
        var pairs = new Dictionary<Guid, Guid>();

        if (root["layout"] is not JsonObject layout)
        {
            return pairs;
        }

        foreach (KeyValuePair<string, JsonNode?> entry in layout)
        {
            if (entry.Value is JsonArray items)
            {
                CollectLayout(items, pairs, depth: 0);
            }
        }

        return pairs;
    }

    private static void CollectLayout(JsonArray items, Dictionary<Guid, Guid> pairs, int depth)
    {
        // Block Grid areas nest. Bound the walk so a hand-edited or imported value cannot
        // drive unbounded recursion.
        if (depth > 10)
        {
            return;
        }

        foreach (JsonNode? node in items)
        {
            if (node is not JsonObject item)
            {
                continue;
            }

            if (TryGuid(item, "contentKey", out Guid contentKey)
                && TryGuid(item, "settingsKey", out Guid settingsKey))
            {
                pairs[contentKey] = settingsKey;
            }

            if (item["areas"] is not JsonArray areas)
            {
                continue;
            }

            foreach (JsonNode? areaNode in areas)
            {
                if (areaNode is JsonObject area && area["items"] is JsonArray areaItems)
                {
                    CollectLayout(areaItems, pairs, depth + 1);
                }
            }
        }
    }

    private static JsonObject? AsObject(object? rawValue)
    {
        switch (rawValue)
        {
            case null:
                return null;
            case JsonObject obj:
                return obj;
            case string text when LooksLikeBlockValue(text):
                try
                {
                    return JsonNode.Parse(text) as JsonObject;
                }
                catch (JsonException)
                {
                    return null;
                }

            default:
                return null;
        }
    }

    private static bool LooksLikeBlockValue(string text)
    {
        string trimmed = text.AsSpan().Trim().ToString();
        return trimmed.StartsWith('{')
            && trimmed.Contains("\"contentData\"", StringComparison.Ordinal);
    }

    private static bool TryGuid(JsonObject obj, string property, out Guid value)
    {
        value = Guid.Empty;
        return obj[property] is JsonValue node
            && node.TryGetValue(out string? text)
            && Guid.TryParse(text, out value);
    }

    private static string? Text(JsonObject obj, string property) =>
        obj[property] is JsonValue node && node.TryGetValue(out string? text) ? text : null;
}
