using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;

/// <summary>A footer's current content, as stored (the draft values of Site Settings or a Footer node).</summary>
public sealed record FooterSeedSource(
    string Variant,
    string? CtaHeading,
    string? CtaText,
    JsonNode? CtaButtons,
    IReadOnlyList<FooterSeedColumn> Columns,
    bool ShowContact,
    bool ShowSocial,
    JsonObject? NewsletterContent = null,
    JsonObject? NewsletterSettings = null);

/// <summary>A Footer Link Column: its title and stored links (Multi URL Picker value).</summary>
public sealed record FooterSeedColumn(string? Title, JsonNode? Links);

/// <summary>The seeded Footer Layout and a short description of each row (shown to the editor).</summary>
public sealed record FooterSeedResult(JsonObject Value, IReadOnlyList<string> Rows);

/// <summary>
/// "Start from this style" (SK-08.6): turns a footer that uses a Footer Style into the same footer built from
/// rows of blocks, so an editor can move and restyle every part instead of starting from an empty grid. The
/// footer's own content (links, call to action, buttons, newsletter) is copied into the blocks; site-wide
/// details (logo, contact, social profiles, copyright, legal links) stay where they are and the blocks read them.
/// </summary>
public static class FooterLayoutSeeder
{
    private static readonly Regex GuidPattern = new("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.Compiled);

    public static FooterSeedResult Seed(FooterSeedSource source, Func<Guid>? newKey = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        Writer w = new(newKey ?? Guid.NewGuid);
        List<string> rows = [];
        string variant = source.Variant.ToLowerInvariant();
        bool hasCta = !string.IsNullOrWhiteSpace(source.CtaHeading) || !string.IsNullOrWhiteSpace(source.CtaText) || HasBlocks(source.CtaButtons);
        bool contactPlaced = false;

        if (variant == "minimal")
        {
            List<JsonObject> brand = [w.Item(FooterBuilderAliases.BrandKey)];
            List<JsonObject> middle = source.ShowSocial ? [w.Item(FooterBuilderAliases.SocialKey, ("style", Dropdown("text")))] : [];
            List<JsonObject> legal = [w.Item(FooterBuilderAliases.LegalKey, align: "end")];
            w.Row("Footer", [brand, middle, legal], ("verticalAlign", Dropdown("center")), ("spacing", Style(new JsonObject { ["preset"] = "compact" })));
            rows.Add("Footer: logo, " + (source.ShowSocial ? "social links, " : string.Empty) + "copyright and legal links");
            return new FooterSeedResult(w.Value(), rows);
        }

        // 1. The call to action.
        if (variant == "agency" && (hasCta || source.ShowContact))
        {
            List<JsonObject> lead = [];
            if (hasCta)
            {
                lead.Add(Text(w, source, statement: true));
                if (HasBlocks(source.CtaButtons))
                {
                    lead.Add(w.Item(FooterBuilderAliases.ButtonsKey, ("buttons", Rekey(source.CtaButtons!, w.NewKey))));
                }
            }

            List<JsonObject> reach = source.ShowContact
                ? [w.Item(FooterBuilderAliases.ContactKey, ("style", Dropdown("large")), ("showAddress", false), ("showHours", false))]
                : [];
            contactPlaced = source.ShowContact;
            w.Row("Statement", [lead, reach], ("columnWidths", Dropdown("wide-first")), ("verticalAlign", Dropdown("end")), ("spacing", Style(new JsonObject { ["preset"] = "spacious" })));
            rows.Add("Statement: call to action" + (source.ShowContact ? " and email/phone" : string.Empty));
        }
        else if (hasCta)
        {
            bool campaign = variant == "campaign";
            List<JsonObject> text = [Text(w, source, statement: campaign)];
            List<JsonObject> buttons = HasBlocks(source.CtaButtons)
                ? [w.Item(FooterBuilderAliases.ButtonsKey, align: campaign ? "start" : "end", values: ("buttons", Rekey(source.CtaButtons!, w.NewKey)))]
                : [];
            string surface = campaign ? "color.primary" : "color.surface.secondary";
            w.Row("Call to action", [text, buttons],
                ("columnWidths", Dropdown("wide-first")),
                ("verticalAlign", Dropdown("center")),
                ("background", Style(new JsonObject { ["kind"] = "semantic", ["colorTokenId"] = surface })),
                ("spacing", Style(new JsonObject { ["preset"] = campaign ? "comfortable" : "compact" })));
            rows.Add("Call to action" + (campaign ? " (brand colour)" : " (light band)"));
        }

        // 2. Logo, link columns, contact: four columns at most; extra groups stack in the last one.
        List<List<JsonObject>> columns = [[w.Item(FooterBuilderAliases.BrandKey)]];
        if (source.ShowSocial)
        {
            columns[0].Add(w.Item(FooterBuilderAliases.SocialKey));
        }

        foreach (FooterSeedColumn column in source.Columns.Where(c => HasItems(c.Links)))
        {
            JsonObject links = w.Item(FooterBuilderAliases.LinksKey, ("title", column.Title), ("links", column.Links!.DeepClone()));
            Place(columns, links);
        }

        if (source.ShowContact && !contactPlaced)
        {
            Place(columns, w.Item(FooterBuilderAliases.ContactKey, ("title", "Contact")));
        }

        bool centered = variant == "centered";
        if (centered)
        {
            foreach (JsonObject item in columns.SelectMany(c => c))
            {
                w.Align(item, "center");
            }
        }

        w.Row("Main", columns, ("columnWidths", Dropdown(centered ? "equal" : "wide-first")), ("phoneLayout", Dropdown(centered ? "center" : "two")));
        rows.Add("Main: logo" + (source.ShowSocial ? " and social links" : string.Empty) + $", {source.Columns.Count(c => HasItems(c.Links))} link column(s)" +
                 (source.ShowContact && !contactPlaced ? ", contact details" : string.Empty));

        // 3. Newsletter signup (Product and Corporate show it).
        if (source.NewsletterContent is not null && FooterLayouts.ShowsNewsletter(variant))
        {
            w.Row("Newsletter", [[w.Copy(source.NewsletterContent, source.NewsletterSettings)]], ("divider", true));
            rows.Add("Newsletter signup");
        }

        // 4. Copyright and legal links.
        w.Row("Bottom bar", [[w.Item(FooterBuilderAliases.LegalKey, align: centered ? "center" : "start")]], ("divider", true), ("spacing", Style(new JsonObject { ["preset"] = "compact" })));
        rows.Add("Bottom bar: copyright and legal links");
        return new FooterSeedResult(w.Value(), rows);
    }

    /// <summary>
    /// A copy of a stored Block List value (e.g. buttons) with new block keys, so the same block never appears
    /// twice in one document.
    /// </summary>
    public static JsonNode Rekey(JsonNode blockValue, Func<Guid> newKey)
    {
        ArgumentNullException.ThrowIfNull(blockValue);
        HashSet<string> keys = new(StringComparer.OrdinalIgnoreCase);
        foreach (string list in new[] { "contentData", "settingsData" })
        {
            foreach (JsonObject element in (blockValue[list] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (element["key"]?.GetValue<string>() is { } key)
                {
                    keys.Add(key);
                }
            }
        }

        Dictionary<string, string> map = keys.ToDictionary(k => k, _ => newKey().ToString(), StringComparer.OrdinalIgnoreCase);
        string json = GuidPattern.Replace(blockValue.ToJsonString(), m => map.TryGetValue(m.Value, out string? replacement) ? replacement : m.Value);
        return JsonNode.Parse(json)!;
    }

    private static JsonObject Text(Writer w, FooterSeedSource source, bool statement) =>
        w.Item(
            FooterBuilderAliases.TextKey,
            ("title", source.CtaHeading),
            ("text", string.IsNullOrWhiteSpace(source.CtaText)
                ? null
                : new JsonObject { ["markup"] = "<p>" + System.Net.WebUtility.HtmlEncode(source.CtaText) + "</p>", ["blocks"] = null }),
            ("style", Dropdown(statement ? "statement" : "standard")));

    private static void Place(List<List<JsonObject>> columns, JsonObject item)
    {
        if (columns.Count < 4)
        {
            columns.Add([item]);
        }
        else
        {
            columns[3].Add(item);
        }
    }

    private static bool HasBlocks(JsonNode? value) => value?["contentData"] is JsonArray { Count: > 0 };

    private static bool HasItems(JsonNode? value) => value is JsonArray { Count: > 0 };

    /// <summary>Dropdown values are stored as a JSON array in a string.</summary>
    private static JsonNode Dropdown(string value) => JsonValue.Create(new JsonArray(value).ToJsonString())!;

    private static JsonObject Style(JsonObject value)
    {
        value["schemaVersion"] = StarterKitSchemaVersions.PropertyEditorValue;
        value["mode"] = "preset";
        return value;
    }

    private sealed class Writer(Func<Guid> newKey)
    {
        private readonly JsonArray _content = [];
        private readonly JsonArray _settings = [];
        private readonly JsonArray _layout = [];

        public Func<Guid> NewKey { get; } = newKey;

        public JsonObject Item(Guid typeKey, params (string Alias, JsonNode? Value)[] values) => Item(typeKey, null, values);

        public JsonObject Item(Guid typeKey, string? align, params (string Alias, JsonNode? Value)[] values)
        {
            Guid content = Element(_content, typeKey, values);
            Guid? settings = align is null ? null : Element(_settings, FooterBuilderAliases.ItemSettingsKey, [(FooterBuilderAliases.Align, Dropdown(align))]);
            JsonObject item = new() { ["contentKey"] = content.ToString(), ["columnSpan"] = 12, ["rowSpan"] = 1, ["areas"] = new JsonArray() };
            if (settings is { } s)
            {
                item["settingsKey"] = s.ToString();
            }

            return item;
        }

        public void Align(JsonObject item, string align)
        {
            if (item["settingsKey"] is not null)
            {
                return;
            }

            item["settingsKey"] = Element(_settings, FooterBuilderAliases.ItemSettingsKey, [(FooterBuilderAliases.Align, Dropdown(align))]).ToString();
        }

        /// <summary>Copies a stored block element (e.g. the footer's Newsletter Signup) with a new key.</summary>
        public JsonObject Copy(JsonObject content, JsonObject? settings)
        {
            JsonObject item = new() { ["columnSpan"] = 12, ["rowSpan"] = 1, ["areas"] = new JsonArray() };
            JsonObject contentCopy = (JsonObject)content.DeepClone();
            contentCopy["key"] = NewKey().ToString();
            _content.Add(contentCopy);
            item["contentKey"] = contentCopy["key"]!.DeepClone();
            if (settings is not null)
            {
                JsonObject settingsCopy = (JsonObject)settings.DeepClone();
                settingsCopy["key"] = NewKey().ToString();
                _settings.Add(settingsCopy);
                item["settingsKey"] = settingsCopy["key"]!.DeepClone();
            }

            return item;
        }

        public void Row(string name, IReadOnlyList<IReadOnlyList<JsonObject>> columns, params (string Alias, JsonNode? Value)[] settings)
        {
            Guid content = Element(_content, FooterBuilderAliases.RowKey, [("internalName", name)]);
            Guid rowSettings = Element(_settings, FooterBuilderAliases.RowSettingsKey, settings);
            Guid[] areaKeys = [FooterBuilderAliases.Column1AreaKey, FooterBuilderAliases.Column2AreaKey, FooterBuilderAliases.Column3AreaKey, FooterBuilderAliases.Column4AreaKey];
            JsonArray areas = [];
            for (int i = 0; i < Math.Min(columns.Count, areaKeys.Length); i++)
            {
                if (columns[i].Count == 0)
                {
                    continue;
                }

                areas.Add(new JsonObject { ["key"] = areaKeys[i].ToString(), ["items"] = new JsonArray(columns[i].Select(c => (JsonNode)c).ToArray()) });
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
