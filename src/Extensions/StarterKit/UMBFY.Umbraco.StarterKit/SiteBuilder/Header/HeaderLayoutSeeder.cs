using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Header;

/// <summary>A header's current content, as stored (the draft values of Site Settings or a Header node).</summary>
/// <param name="Variant">The Header Style id (standard, floating, centered, split, minimal, overlay, landing, navbar).</param>
/// <param name="UtilityBar">Whether the utility bar (contact details and secondary links) is on.</param>
/// <param name="UtilityMenu">The stored Utility Menu picker value (a document UDI), if any.</param>
/// <param name="Buttons">The stored Header Buttons (Block List value), if any.</param>
public sealed record HeaderSeedSource(string Variant, bool UtilityBar, string? UtilityMenu, JsonNode? Buttons);

/// <summary>The seeded Header Layout and a short description of each row (shown to the editor).</summary>
public sealed record HeaderSeedResult(JsonObject Value, IReadOnlyList<string> Rows);

/// <summary>
/// "Start from this style" (SK-08.7): turns a header that uses a Header Style into the same header built from
/// rows of blocks. The Menu block is left empty so it keeps following the header's own Menu (including automatic
/// menus); buttons are copied with new keys; the utility bar becomes a compact top row.
/// </summary>
public static class HeaderLayoutSeeder
{
    public static HeaderSeedResult Seed(HeaderSeedSource source, Func<Guid>? newKey = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        Writer w = new(newKey ?? Guid.NewGuid);
        List<string> rows = [];
        string variant = source.Variant.ToLowerInvariant();
        bool landing = variant == "landing";

        // 1. The utility bar: contact details at the start, secondary links at the end.
        if (source.UtilityBar)
        {
            List<JsonObject> links = string.IsNullOrWhiteSpace(source.UtilityMenu)
                ? []
                : [w.Item(HeaderBuilderAliases.LinksKey, ("menu", source.UtilityMenu))];
            w.Row("Top bar", [w.Item(HeaderBuilderAliases.ContactKey)], [], links,
                (HeaderBuilderAliases.Height, Dropdown("compact")),
                ("background", Style(new JsonObject { ["kind"] = "semantic", ["colorTokenId"] = "color.surface.inverse" })),
                ("textToken", Style(new JsonObject { ["tokenId"] = "color.text.inverse" })));
            rows.Add("Top bar: contact details" + (links.Count > 0 ? " and secondary links" : string.Empty));
        }

        // 2. The main bar, laid out like the Header Style.
        JsonObject logo = w.Item(HeaderBuilderAliases.LogoKey);
        List<JsonObject> buttons = HasBlocks(source.Buttons)
            ? [w.Item(HeaderBuilderAliases.ButtonsKey, ("buttons", FooterLayoutSeeder.Rekey(source.Buttons!, w.NewKey)))]
            : [];
        JsonObject? menu = landing ? null : w.Item(HeaderBuilderAliases.MenuKey);

        List<JsonObject> start = [], center = [], end = [];
        string layout;
        switch (variant)
        {
            case "landing":
                start.Add(logo);
                end.AddRange(buttons);
                layout = "logo, buttons";
                break;
            case "centered":
                start.Add(logo);
                center.Add(menu!);
                end.AddRange(buttons);
                layout = "logo, menu in the centre, buttons";
                break;
            case "split":
                start.Add(menu!);
                center.Add(logo);
                end.AddRange(buttons);
                layout = "menu, logo in the centre, buttons";
                break;
            default:
                start.Add(logo);
                end.Add(menu!);
                end.AddRange(buttons);
                layout = "logo, menu and buttons";
                break;
        }

        List<(string Alias, JsonNode? Value)> settings = [];
        if (variant == "floating")
        {
            settings.Add((HeaderBuilderAliases.Shape, Dropdown("floating")));
        }

        if (variant == "minimal")
        {
            settings.Add((HeaderBuilderAliases.Height, Dropdown("compact")));
        }

        w.Row("Main bar", start, center, end, [.. settings]);
        rows.Add((variant == "floating" ? "Floating main bar: " : "Main bar: ") + layout);
        return new HeaderSeedResult(w.Value(), rows);
    }

    private static bool HasBlocks(JsonNode? value) => value?["contentData"] is JsonArray { Count: > 0 };

    /// <summary>Dropdown values are stored as a JSON array in a string.</summary>
    private static JsonNode Dropdown(string value) => JsonValue.Create(new JsonArray(value).ToJsonString())!;

    private static JsonObject Style(JsonObject value)
    {
        value["schemaVersion"] = Core.StarterKitSchemaVersions.PropertyEditorValue;
        value["mode"] = "preset";
        return value;
    }

    private sealed class Writer(Func<Guid> newKey)
    {
        private readonly JsonArray _content = [];
        private readonly JsonArray _settings = [];
        private readonly JsonArray _layout = [];

        public Func<Guid> NewKey { get; } = newKey;

        public JsonObject Item(Guid typeKey, params (string Alias, JsonNode? Value)[] values) =>
            new() { ["contentKey"] = Element(_content, typeKey, values).ToString(), ["columnSpan"] = 12, ["rowSpan"] = 1, ["areas"] = new JsonArray() };

        public void Row(string name, List<JsonObject> start, List<JsonObject> center, List<JsonObject> end, params (string Alias, JsonNode? Value)[] settings)
        {
            Guid content = Element(_content, HeaderBuilderAliases.RowKey, [("internalName", name)]);
            Guid rowSettings = Element(_settings, HeaderBuilderAliases.RowSettingsKey, settings);
            JsonArray areas = [];
            foreach ((Guid area, List<JsonObject> items) in new[]
                     {
                         (HeaderBuilderAliases.ZoneStartAreaKey, start),
                         (HeaderBuilderAliases.ZoneCenterAreaKey, center),
                         (HeaderBuilderAliases.ZoneEndAreaKey, end),
                     })
            {
                if (items.Count > 0)
                {
                    areas.Add(new JsonObject { ["key"] = area.ToString(), ["items"] = new JsonArray(items.Select(i => (JsonNode)i).ToArray()) });
                }
            }

            _layout.Add(new JsonObject
            {
                ["contentKey"] = content.ToString(),
                ["settingsKey"] = rowSettings.ToString(),
                ["columnSpan"] = 12,
                ["rowSpan"] = 1,
                ["areas"] = areas,
            });
        }

        public JsonObject Value() => new()
        {
            ["layout"] = new JsonObject { ["Umbraco.BlockGrid"] = _layout },
            ["contentData"] = _content,
            ["settingsData"] = _settings,
            ["expose"] = new JsonArray(_content.OfType<JsonObject>()
                .Select(c => (JsonNode)new JsonObject { ["contentKey"] = c["key"]!.DeepClone(), ["culture"] = null, ["segment"] = null })
                .ToArray()),
        };

        private Guid Element(JsonArray target, Guid typeKey, IEnumerable<(string Alias, JsonNode? Value)> values)
        {
            Guid key = NewKey();
            JsonArray stored = [];
            foreach ((string alias, JsonNode? value) in values)
            {
                if (value is null || (value is JsonValue v && v.TryGetValue(out string? text) && string.IsNullOrWhiteSpace(text)))
                {
                    continue;
                }

                stored.Add(new JsonObject { ["alias"] = alias, ["value"] = value, ["culture"] = null, ["segment"] = null });
            }

            target.Add(new JsonObject { ["contentTypeKey"] = typeKey.ToString(), ["key"] = key.ToString(), ["values"] = stored });
            return key;
        }
    }
}
