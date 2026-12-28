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

    /// <summary>
    /// The cultures this block instance is exposed to, or null when the value carries no
    /// exposure information.
    /// <para>
    /// Umbraco records exposure per block per culture: a block added while editing one
    /// variant exists in <c>contentData</c> but is not part of another variant until it is
    /// exposed there. Publishing a culture must not validate a block that culture does not
    /// have, and a null entry in the exposure list means "every culture".
    /// </para>
    /// </summary>
    public IReadOnlyList<string?>? ExposedCultures { get; init; }

    /// <summary>
    /// Whether this block takes part in the given culture's variant. True when the value
    /// carries no exposure information, because older values and invariant properties have
    /// none and under-validating is the worse failure.
    /// </summary>
    public bool IsExposedTo(string? culture)
    {
        if (ExposedCultures is null)
        {
            return true;
        }

        foreach (string? exposed in ExposedCultures)
        {
            // A null exposure culture means the block is part of every variant.
            if (exposed is null
                || string.Equals(exposed, culture, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// The blocks a property value holds, and what reading its layout established.
/// </summary>
public sealed record BlockReadResult
{
    /// <summary>The blocks that are actually placed, in layout order.</summary>
    public required IReadOnlyList<BlockElement> Elements { get; init; }

    /// <summary>
    /// True when the value carried a usable layout, so <see cref="Elements"/> is the set of
    /// blocks that are really placed. False when no layout could be read, in which case
    /// every <c>contentData</c> entry is returned instead — under-validating is the worse
    /// failure, so an unreadable layout falls back to validating everything.
    /// </summary>
    public required bool LayoutResolved { get; init; }

    /// <summary>
    /// <c>contentData</c> entries the layout does not place: blocks an editor deleted whose
    /// data Umbraco has not pruned yet, and blocks left behind by an exposure change. They
    /// are not validated — an editor cannot see or fix them, so a violation against one
    /// would be an unfixable publish block.
    /// </summary>
    public required int OrphanedCount { get; init; }

    /// <summary>An empty result.</summary>
    public static BlockReadResult Empty { get; } = new()
    {
        Elements = Array.Empty<BlockElement>(),
        LayoutResolved = false,
        OrphanedCount = 0,
    };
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
    /// Returns the block instances a property value actually places, or an empty list when
    /// the value is not a block editor value.
    /// </summary>
    public static IReadOnlyList<BlockElement> Read(object? rawValue) => ReadDetailed(rawValue).Elements;

    /// <summary>
    /// Returns the blocks a property value places, in layout order, plus what reading the
    /// layout established.
    /// <para>
    /// Only blocks the layout places are returned. A block editor's <c>contentData</c> is a
    /// flat bag that can outlive the layout entry that referenced it: deleting a block, or
    /// changing which cultures a block is exposed to, can leave data behind. Validating
    /// every <c>contentData</c> entry would raise a conditional requirement against a block
    /// no editor can see, and no amount of editing would clear it — the document simply
    /// could not be published. Resolving the layout first is what stops that.
    /// </para>
    /// <para>
    /// When no layout can be read at all, every entry is returned and
    /// <see cref="BlockReadResult.LayoutResolved"/> is false. Skipping blocks because the
    /// layout was unreadable would silently stop enforcing rules, which is the worse
    /// failure of the two.
    /// </para>
    /// </summary>
    public static BlockReadResult ReadDetailed(object? rawValue)
    {
        JsonObject? root = AsObject(rawValue);
        if (root is null || root["contentData"] is not JsonArray contentData)
        {
            return BlockReadResult.Empty;
        }

        Dictionary<Guid, BlockElement> settings = ReadSettings(root);
        LayoutIndex layout = ReadLayout(root);
        Dictionary<Guid, List<string?>>? exposure = ReadExposure(root);

        // Index contentData by key so the layout can drive the order.
        var byKey = new Dictionary<Guid, JsonObject>();
        var inFileOrder = new List<(Guid Key, JsonObject Node)>();

        foreach (JsonNode? node in contentData)
        {
            if (node is not JsonObject block || !TryGuid(block, "key", out Guid key))
            {
                continue;
            }

            // A duplicated key is data corruption; the first wins, which is what Umbraco's
            // own lookup does.
            if (byKey.TryAdd(key, block))
            {
                inFileOrder.Add((key, block));
            }
        }

        IReadOnlyList<(Guid Key, JsonObject Node)> ordered;
        int orphaned;

        if (layout.Resolved)
        {
            var placed = new List<(Guid, JsonObject)>();
            foreach (Guid contentKey in layout.ContentKeys)
            {
                if (byKey.TryGetValue(contentKey, out JsonObject? node))
                {
                    placed.Add((contentKey, node));
                }
            }

            ordered = placed;
            orphaned = inFileOrder.Count - placed.Count;
        }
        else
        {
            ordered = inFileOrder;
            orphaned = 0;
        }

        var elements = new List<BlockElement>(ordered.Count);
        int index = 0;

        foreach ((Guid key, JsonObject block) in ordered)
        {
            if (!TryGuid(block, "contentTypeKey", out Guid contentTypeKey))
            {
                continue;
            }

            BlockElement? blockSettings = null;
            if (layout.SettingsKeyByContentKey.TryGetValue(key, out Guid settingsKey)
                && settings.TryGetValue(settingsKey, out BlockElement? resolved))
            {
                blockSettings = resolved;
            }

            IReadOnlyList<string?>? exposedCultures = null;
            if (exposure is not null)
            {
                // A value that carries an exposure list but no entry for this block means
                // the block is exposed nowhere, which is different from "no information".
                exposedCultures = exposure.TryGetValue(key, out List<string?>? cultures)
                    ? cultures
                    : Array.Empty<string?>();
            }

            elements.Add(new BlockElement
            {
                Key = key,
                ContentTypeKey = contentTypeKey,
                Values = block["values"] as JsonArray ?? [],
                Settings = blockSettings,
                Index = index++,
                ExposedCultures = exposedCultures,
            });
        }

        return new BlockReadResult
        {
            Elements = elements,
            LayoutResolved = layout.Resolved,
            OrphanedCount = Math.Max(0, orphaned),
        };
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
    /// Reads the per-block, per-culture exposure list, or null when the value carries none.
    /// <para>
    /// Umbraco 15 added <c>expose</c> to block editor values so a block can exist in
    /// <c>contentData</c> without being part of every variant. Returning null for a value
    /// that has no such list keeps older values and invariant properties validating exactly
    /// as before.
    /// </para>
    /// </summary>
    private static Dictionary<Guid, List<string?>>? ReadExposure(JsonObject root)
    {
        if (root["expose"] is not JsonArray expose)
        {
            return null;
        }

        var map = new Dictionary<Guid, List<string?>>();

        foreach (JsonNode? node in expose)
        {
            if (node is not JsonObject entry || !TryGuid(entry, "contentKey", out Guid contentKey))
            {
                continue;
            }

            if (!map.TryGetValue(contentKey, out List<string?>? cultures))
            {
                cultures = [];
                map[contentKey] = cultures;
            }

            cultures.Add(Text(entry, "culture"));
        }

        return map;
    }

    /// <summary>The layout's content keys, in order, and their settings pairings.</summary>
    private readonly record struct LayoutIndex(
        bool Resolved,
        IReadOnlyList<Guid> ContentKeys,
        Dictionary<Guid, Guid> SettingsKeyByContentKey);

    /// <summary>
    /// Reads the layout: which blocks are placed, in which order, and which settings entry
    /// each is paired with.
    /// <para>
    /// Block Grid nests layout entries in <c>areas</c>, so the walk is recursive. Both
    /// editors keep their layout under a single property of the <c>layout</c> object named
    /// after the editor alias, so the walk reads whatever is there rather than hard-coding
    /// either name.
    /// </para>
    /// </summary>
    private static LayoutIndex ReadLayout(JsonObject root)
    {
        var contentKeys = new List<Guid>();
        var pairs = new Dictionary<Guid, Guid>();

        if (root["layout"] is not JsonObject layout)
        {
            return new LayoutIndex(false, contentKeys, pairs);
        }

        bool sawArray = false;

        foreach (KeyValuePair<string, JsonNode?> entry in layout)
        {
            if (entry.Value is JsonArray items)
            {
                sawArray = true;
                CollectLayout(items, contentKeys, pairs, depth: 0);
            }
        }

        // An empty layout array is a real answer: the editor cleared every block. An absent
        // or unrecognised layout is not, and falls back to validating everything.
        return new LayoutIndex(sawArray, contentKeys, pairs);
    }

    private static void CollectLayout(
        JsonArray items,
        List<Guid> contentKeys,
        Dictionary<Guid, Guid> pairs,
        int depth)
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

            if (TryGuid(item, "contentKey", out Guid contentKey))
            {
                contentKeys.Add(contentKey);

                if (TryGuid(item, "settingsKey", out Guid settingsKey))
                {
                    pairs[contentKey] = settingsKey;
                }
            }

            if (item["areas"] is not JsonArray areas)
            {
                continue;
            }

            foreach (JsonNode? areaNode in areas)
            {
                if (areaNode is JsonObject area && area["items"] is JsonArray areaItems)
                {
                    CollectLayout(areaItems, contentKeys, pairs, depth + 1);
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

            // A nested block value arrives as a JSON string *inside* the outer block's
            // values array, so it reaches here as a JsonValue rather than a C# string.
            // Missing this meant a block nested inside a block was never read, and its
            // rules silently did not run at publish.
            case JsonValue value when value.TryGetValue(out string? nested) && nested is not null:
                return AsObject(nested);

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
