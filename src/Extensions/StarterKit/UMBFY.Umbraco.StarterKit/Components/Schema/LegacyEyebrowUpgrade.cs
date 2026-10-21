using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// 0.78: the separate "Eyebrow (legacy)" field of sections whose Heading editor has its own eyebrow (Hero, Feature
/// Grid, Text + Image, CTA, …) moves into the heading, and then the field is removed.
/// </summary>
public interface ILegacyEyebrowUpgrade
{
    LegacyEyebrowUpgradeResult Run();
}

/// <param name="PagesUpdated">Pages whose blocks were moved.</param>
/// <param name="IsComplete">True once every field is removed (no current or published version holds a legacy eyebrow).</param>
/// <param name="Messages">What was done or is still pending, for the log and the upgrade notes.</param>
public sealed record LegacyEyebrowUpgradeResult(int PagesUpdated, bool IsComplete, IReadOnlyList<string> Messages);

/// <summary>
/// The renderer showed the legacy eyebrow only when the heading had none, so moving it into an empty heading eyebrow
/// renders the same page. A page with no pending changes is published again; a page with unpublished changes is only
/// saved (nothing an editor has not published goes live), and the field stays until such pages are published, so
/// their live version keeps its eyebrow.
/// </summary>
public sealed class LegacyEyebrowUpgrade : ILegacyEyebrowUpgrade
{
    private const int PageSize = 200;
    private readonly IContentService _content;
    private readonly IContentTypeService _contentTypes;
    private readonly IScopeProvider _scopes;
    private readonly ILogger<LegacyEyebrowUpgrade> _logger;

    public LegacyEyebrowUpgrade(IContentService content, IContentTypeService contentTypes, IScopeProvider scopes, ILogger<LegacyEyebrowUpgrade> logger)
    {
        _content = content;
        _contentTypes = contentTypes;
        _scopes = scopes;
        _logger = logger;
    }

    public LegacyEyebrowUpgradeResult Run()
    {
        List<string> messages = [];
        if (!LegacyEyebrow.ElementKeys.Any(NeedsCleanup))
        {
            return new LegacyEyebrowUpgradeResult(0, true, messages);
        }

        int updated = 0;
        bool failed = false;
        foreach (IContent root in _content.GetRootContent())
        {
            foreach (IContent node in Descendants(root).Prepend(root))
            {
                try
                {
                    if (Upgrade(node))
                    {
                        updated++;
                    }
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    failed = true;
                    _logger.LogWarning(ex, "Could not move legacy eyebrows on {Key}", node.Key);
                    messages.Add($"Eyebrows on \"{node.Name}\" could not be moved into the heading: {ex.Message}");
                }
            }
        }

        if (updated > 0)
        {
            messages.Add($"Eyebrows moved into the heading on {updated} page(s).");
        }

        int pending = failed ? -1 : PagesStillShowingLegacyEyebrow();
        if (pending != 0)
        {
            if (pending > 0)
            {
                messages.Add($"The legacy Eyebrow field stays until {pending} page(s) with unpublished changes are published.");
            }

            return new LegacyEyebrowUpgradeResult(updated, false, messages);
        }

        return new LegacyEyebrowUpgradeResult(updated, RemoveFields(messages), messages);
    }

    private bool NeedsCleanup(Guid key) =>
        _contentTypes.Get(key) is { } type && (HasField(type) || EmptyAdvancedTab(type) is not null);

    private static bool HasField(IContentType type) => type.PropertyTypes.Any(p => p.Alias == LegacyEyebrow.Alias);

    /// <summary>The Advanced tab only ever held the legacy field on these sections; an emptied one is left-over clutter.</summary>
    private static PropertyGroup? EmptyAdvancedTab(IContentType type) =>
        type.PropertyGroups.FirstOrDefault(g => g.Alias == "advanced" && (g.PropertyTypes is null || g.PropertyTypes.Count == 0));

    private bool Upgrade(IContent node)
    {
        // Read before changing anything: SetValue marks the page as edited.
        bool republish = SiteBuilder.Published.PublishedContentCompat.IsPublished(node) &&
                         !SiteBuilder.Published.PublishedContentCompat.HasDraftChanges(node);
        bool changed = false;
        foreach (IProperty property in node.Properties)
        {
            foreach (IPropertyValue value in property.Values.ToList())
            {
                if (LegacyEyebrow.MoveIntoHeadings(value.EditedValue as string) is { } moved)
                {
                    node.SetValue(property.Alias, moved, value.Culture, value.Segment);
                    changed = true;
                }
            }
        }

        if (!changed)
        {
            return false;
        }

        _content.Save(node, SiteBuilder.Settings.WebsiteSettingsProvisioner.SystemUserId);
        if (republish)
        {
            PublishResult result = _content.Publish(node, ["*"], SiteBuilder.Settings.WebsiteSettingsProvisioner.SystemUserId);
            if (!result.Success)
            {
                _logger.LogWarning("Eyebrows on {Key} were saved but not published: {Status}", node.Key, result.Result);
            }
        }

        return true;
    }

    /// <summary>Pages whose current draft or published version still holds a legacy eyebrow.</summary>
    private int PagesStillShowingLegacyEyebrow()
    {
        using IScope scope = _scopes.CreateScope(autoComplete: true);
        string current = scope.SqlContext.SqlSyntax.GetQuotedColumnName("current");
        List<(int NodeId, string Json)> rows = scope.Database.Fetch<VersionValue>(
                "SELECT cv.nodeId AS NodeId, pd.textValue AS Json FROM umbracoPropertyData pd " +
                "INNER JOIN umbracoContentVersion cv ON cv.id = pd.versionId " +
                "LEFT JOIN umbracoDocumentVersion dv ON dv.id = cv.id " +
                $"WHERE (cv.{current} = 1 OR dv.published = 1) AND pd.textValue LIKE @0",
                "%" + LegacyEyebrow.Alias + "%")
            .Select(r => (r.NodeId, r.Json ?? string.Empty))
            .ToList();
        return rows.Where(r => LegacyEyebrow.Holds(r.Json)).Select(r => r.NodeId).Distinct().Count();
    }

    /// <summary>Removes the fields (and emptied Advanced tabs); false when one could not be saved, so it is tried again.</summary>
    private bool RemoveFields(List<string> messages)
    {
        bool done = true;
        foreach (Guid key in LegacyEyebrow.ElementKeys)
        {
            if (_contentTypes.Get(key) is not { } type)
            {
                continue;
            }

            bool removedField = HasField(type);
            if (removedField)
            {
                type.RemovePropertyType(LegacyEyebrow.Alias);
            }

            PropertyGroup? emptyTab = EmptyAdvancedTab(type);
            if (emptyTab is not null)
            {
                type.RemovePropertyGroup(emptyTab.Alias);
            }

            if (!removedField && emptyTab is null)
            {
                continue;
            }

            ContentTypeOperationStatus status = _contentTypes.UpdateAsync(type, Constants.Security.SuperUserKey).GetAwaiter().GetResult().Result;
            if (status != ContentTypeOperationStatus.Success)
            {
                _logger.LogWarning("Could not remove the legacy eyebrow of {Alias}: {Status}", type.Alias, status);
                messages.Add($"The legacy Eyebrow field of {type.Name} could not be removed ({status}); it is tried again on the next start.");
                done = false;
            }
            else if (removedField)
            {
                messages.Add($"Removed the legacy Eyebrow field of {type.Name}.");
            }
        }

        return done;
    }

    private IEnumerable<IContent> Descendants(IContent root)
    {
        long page = 0;
        long total;
        do
        {
            IEnumerable<IContent> batch = _content.GetPagedDescendants(root.Id, page++, PageSize, out total);
            foreach (IContent node in batch)
            {
                yield return node;
            }
        }
        while (page * PageSize < total);
    }

    private sealed class VersionValue
    {
        public int NodeId { get; set; }

        public string? Json { get; set; }
    }
}

/// <summary>Moves a section's legacy eyebrow into its heading inside stored Block List / Block Grid JSON.</summary>
public static class LegacyEyebrow
{
    public const string Alias = "eyebrow";
    private const string HeadingAlias = "heading";
    private const string LevelAlias = "headingLevel";
    private static readonly JsonSerializerOptions Plain = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Sections whose Heading editor owns the eyebrow (their old separate field is the legacy one).</summary>
    public static IReadOnlyList<Guid> ElementKeys => StarterKitComponentSchemaInstaller.EyebrowInHeadingElements;

    /// <summary>The JSON with every legacy eyebrow moved into its heading, or null when there was none.</summary>
    public static string? MoveIntoHeadings(string? json)
    {
        if (Parse(json) is not { } root)
        {
            return null;
        }

        return Walk(root, move: true) ? root.ToJsonString(Plain) : null;
    }

    /// <summary>True when a block of one of these sections holds a non-empty legacy eyebrow.</summary>
    public static bool Holds(string? json) => Parse(json) is { } root && Walk(root, move: false);

    private static JsonNode? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || !json.Contains(Alias, StringComparison.Ordinal) ||
            !ElementKeys.Any(k => json.Contains(k.ToString("D"), StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Moves (or, with move false, only finds) legacy eyebrows below the node; true when there was one.</summary>
    private static bool Walk(JsonNode node, bool move)
    {
        bool found = false;
        switch (node)
        {
            case JsonObject obj:
                if (IsSection(obj))
                {
                    found |= Block(obj, move);
                }

                foreach (KeyValuePair<string, JsonNode?> property in obj.ToList())
                {
                    found |= Child(property.Value, move, replacement => obj[property.Key] = replacement);
                }

                break;
            case JsonArray array:
                for (int i = 0; i < array.Count; i++)
                {
                    int index = i;
                    found |= Child(array[i], move, replacement => array[index] = replacement);
                }

                break;
        }

        return found;
    }

    /// <summary>Nested block values stored as a JSON string (older block formats) are walked too.</summary>
    private static bool Child(JsonNode? value, bool move, Action<JsonNode> replace)
    {
        if (value is JsonObject or JsonArray)
        {
            return Walk(value, move);
        }

        if (value is JsonValue text && text.GetValueKind() == JsonValueKind.String &&
            text.GetValue<string>() is { } raw && raw.TrimStart() is { Length: > 0 } trimmed && trimmed[0] is '[' or '{')
        {
            if (move)
            {
                if (MoveIntoHeadings(raw) is { } moved)
                {
                    replace(JsonValue.Create(moved));
                    return true;
                }

                return false;
            }

            return Holds(raw);
        }

        return false;
    }

    private static bool IsSection(JsonObject obj) =>
        obj["contentTypeKey"]?.GetValueKind() == JsonValueKind.String &&
        Guid.TryParse(obj["contentTypeKey"]!.GetValue<string>(), out Guid key) &&
        ElementKeys.Contains(key);

    private static bool Block(JsonObject block, bool move)
    {
        // Current format: values[] of { alias, value }. Before Umbraco 15: the alias is a key of the block.
        if (block["values"] is JsonArray values)
        {
            // One entry per culture and segment of a variant section; each moves into the heading of the same variant.
            List<JsonObject> filled = values.OfType<JsonObject>().Where(e => Is(e, Alias) && Text(e["value"]) is not null).ToList();
            if (filled.Count == 0)
            {
                return false;
            }

            if (move)
            {
                foreach (JsonObject eyebrowEntry in filled)
                {
                    string eyebrow = Text(eyebrowEntry["value"])!;
                    JsonObject? headingEntry = Variant(values, HeadingAlias, eyebrowEntry);
                    JsonNode heading = WithEyebrow(headingEntry?["value"]?.DeepClone(), eyebrow, Text(Variant(values, LevelAlias, eyebrowEntry)?["value"]));
                    if (headingEntry is null)
                    {
                        values.Add(new JsonObject
                        {
                            ["alias"] = HeadingAlias,
                            ["culture"] = eyebrowEntry["culture"]?.DeepClone(),
                            ["segment"] = eyebrowEntry["segment"]?.DeepClone(),
                            ["value"] = heading,
                        });
                    }
                    else
                    {
                        headingEntry["value"] = heading;
                    }
                }

                // Empty legacy entries go too: the field is removed afterwards.
                foreach (JsonObject entry in values.OfType<JsonObject>().Where(e => Is(e, Alias)).ToList())
                {
                    values.Remove(entry);
                }
            }

            return true;
        }

        if (Text(block[Alias]) is { } legacy)
        {
            if (move)
            {
                block[HeadingAlias] = WithEyebrow(block[HeadingAlias]?.DeepClone(), legacy, Text(block[LevelAlias]));
                block.Remove(Alias);
            }

            return true;
        }

        return false;
    }

    private static bool Is(JsonObject entry, string alias) =>
        entry["alias"]?.GetValueKind() == JsonValueKind.String && entry["alias"]!.GetValue<string>() == alias;

    /// <summary>The entry of the alias for the same culture and segment as the given entry.</summary>
    private static JsonObject? Variant(JsonArray values, string alias, JsonObject of) =>
        values.OfType<JsonObject>().FirstOrDefault(e =>
            Is(e, alias) && Same(e["culture"], of["culture"]) && Same(e["segment"], of["segment"]));

    private static bool Same(JsonNode? a, JsonNode? b) => (Text(a) ?? string.Empty) == (Text(b) ?? string.Empty);

    private static string? Text(JsonNode? value) =>
        value is JsonValue v && v.GetValueKind() == JsonValueKind.String && v.GetValue<string>().Trim() is { Length: > 0 } s ? s : null;

    /// <summary>
    /// The heading value with the eyebrow added when it has none, in its own form (object, or JSON text). Plain text
    /// (a heading saved before the Heading editor) becomes the editor's object, keeping the legacy heading level.
    /// </summary>
    private static JsonNode WithEyebrow(JsonNode? heading, string eyebrow, string? level)
    {
        switch (heading)
        {
            case JsonObject obj:
                if (Text(obj[Alias]) is null)
                {
                    obj[Alias] = eyebrow;
                }

                return obj;
            case JsonValue value when Text(value) is { } text && text.StartsWith('{'):
                try
                {
                    if (JsonNode.Parse(text) is JsonObject parsed)
                    {
                        return JsonValue.Create(WithEyebrow(parsed, eyebrow, level).ToJsonString(Plain))!;
                    }
                }
                catch (JsonException)
                {
                    // Not the editor's JSON: treated as plain text below.
                }

                return PlainHeading(text, eyebrow, level);
            case JsonValue value when Text(value) is { } text:
                return PlainHeading(text, eyebrow, level);
            default:
                return new JsonObject { ["text"] = string.Empty, [Alias] = eyebrow };
        }
    }

    private static JsonObject PlainHeading(string text, string eyebrow, string? level)
    {
        JsonObject heading = new() { ["text"] = text, [Alias] = eyebrow };
        string? tag = level?.Trim().ToLowerInvariant();
        if (tag is { Length: 1 } && char.IsAsciiDigit(tag[0]))
        {
            tag = "h" + tag;
        }

        // Same rule as HeadingValue.Read for a plain-text heading with a level field.
        if (tag is not null && HeadingValue.Elements.Contains(tag))
        {
            heading["element"] = tag;
        }

        return heading;
    }
}
