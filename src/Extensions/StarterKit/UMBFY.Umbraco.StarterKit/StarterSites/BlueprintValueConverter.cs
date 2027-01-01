using System.Globalization;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.StarterSites;

/// <summary>A property as the importer needs to see it: its editor and, for block editors, the allowed blocks.</summary>
public sealed record BlueprintProperty(
    string Alias,
    string EditorAlias,
    IReadOnlyList<Guid> AllowedElementKeys,
    IReadOnlyDictionary<Guid, BlueprintGridBlock> GridBlocks);

/// <summary>Block Grid block configuration: settings element and named areas.</summary>
public sealed record BlueprintGridBlock(Guid ContentKey, Guid? SettingsKey, IReadOnlyDictionary<string, Guid> Areas);

/// <summary>An element or document type with its (composed) properties.</summary>
public sealed record BlueprintContentType(Guid Key, string Alias, IReadOnlyDictionary<string, BlueprintProperty> Properties);

/// <summary>Read-only view of the installed schema (content types, data types, block configuration).</summary>
public interface IBlueprintSchema
{
    BlueprintContentType? Get(string alias);

    BlueprintContentType? Get(Guid key);
}

/// <summary>Keys created during an import, used to resolve <c>$page:</c> / <c>$media:</c> references.</summary>
public sealed class BlueprintReferences
{
    public BlueprintReferences(string siteName, DateTime today)
    {
        SiteName = siteName;
        Today = today.Date;
    }

    public string SiteName { get; }

    public DateTime Today { get; }

    public Dictionary<string, Guid> Pages { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, string> PageNames { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, Guid> Media { get; } = new(StringComparer.Ordinal);

    /// <summary>Menus, headers and footers created under the site's settings.</summary>
    public Dictionary<string, Guid> Settings { get; } = new(StringComparer.Ordinal);

    public List<string> Warnings { get; } = [];
}

/// <summary>
/// Converts compact blueprint values into the stored format of the target property editor, so kits
/// can say <c>"image": "$media:hero"</c> or <c>"buttons": [{ "label": "Contact", "page": "contact" }]</c>.
/// </summary>
public sealed class BlueprintValueConverter
{
    public const string RichText = "Umbraco.RichText";
    public const string MediaPicker = "Umbraco.MediaPicker3";
    public const string MultiUrlPicker = "Umbraco.MultiUrlPicker";
    public const string ContentPicker = "Umbraco.ContentPicker";
    public const string MultiNodeTreePicker = "Umbraco.MultiNodeTreePicker";
    public const string Dropdown = "Umbraco.DropDown.Flexible";
    public const string Boolean = "Umbraco.TrueFalse";
    public const string Integer = "Umbraco.Integer";
    public const string Decimal = "Umbraco.Decimal";
    public const string DateTimeEditor = "Umbraco.DateTime";
    public const string DateTimeWithTimeZoneEditor = "Umbraco.DateTimeWithTimeZone";
    public const string BlockList = "Umbraco.BlockList";
    public const string BlockGrid = "Umbraco.BlockGrid";
    public const string PlainJson = "Umbraco.Plain.Json";

    private const string ButtonElement = "umbfyButton";
    private const string SocialLinkElement = "umbfySocialLink";
    private const string MenuItemElement = "umbfyMenuItem";
    private const string MenuSubItemElement = "umbfyMenuSubItem";

    /// <summary>Short block names usable in blueprints instead of element aliases.</summary>
    public static readonly IReadOnlyDictionary<string, string> BlockTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["hero"] = "umbfyHero",
        ["heroSlider"] = "umbfyHeroSlider",
        ["text"] = "umbfyTextSection",
        ["textImage"] = "umbfyContentMedia",
        ["features"] = "umbfyFeatureGrid",
        ["iconList"] = "umbfyIconList",
        ["cards"] = "umbfyCardGrid",
        ["listing"] = "umbfyRelatedContent",
        ["testimonials"] = "umbfyTestimonials",
        ["stats"] = "umbfyStatistics",
        ["logos"] = "umbfyLogoCloud",
        ["cta"] = "umbfyCtaBanner",
        ["pricing"] = "umbfyPricing",
        ["faq"] = "umbfyFaq",
        ["tabs"] = "umbfyTabs",
        ["gallery"] = "umbfyImageGallery",
        ["instagram"] = "umbfyInstagramFeed",
        ["instagramFeed"] = "umbfyInstagramFeed",
        ["video"] = "umbfyVideoEmbed",
        ["section"] = "umbfySection",
        ["twoColumns"] = "umbfyTwoColumns",
        ["threeColumns"] = "umbfyThreeColumns",
        ["image"] = "umbfyImage",
        ["spacer"] = "umbfySpacer",
        ["contactForm"] = "umbfyContactForm",
        ["searchResults"] = "umbfySearchResults",
        ["newsletter"] = "umbfyNewsletterSignup",
        ["team"] = "umbfyTeam",
        ["process"] = "umbfyProcess",
        ["countdown"] = "umbfyCountdown",
        ["schedule"] = "umbfySchedule",
        ["caseStudy"] = "umbfyCaseStudy",
        ["caseStudies"] = "umbfyCaseStudy",
        ["map"] = "umbfyMap",
        ["embed"] = "umbfyEmbed",
        ["html"] = "umbfyHtmlEmbed",
        ["htmlEmbed"] = "umbfyHtmlEmbed",
        ["siteMap"] = "umbfySiteMap",
        ["sitemap"] = "umbfySiteMap",
        ["code"] = "umbfyCodeBlock",

        // Footer Builder (SK-08.6)
        ["footerRow"] = "umbfyFooterRow",
        ["footerBrand"] = "umbfyFooterBrand",
        ["footerLinks"] = "umbfyFooterLinks",
        ["footerContact"] = "umbfyFooterContact",
        ["footerSocial"] = "umbfyFooterSocial",
        ["footerText"] = "umbfyFooterText",
        ["footerButtons"] = "umbfyFooterButtons",
        ["footerImage"] = "umbfyFooterImage",
        ["footerLegal"] = "umbfyFooterLegal",

        // Header Builder (SK-08.7)
        ["headerRow"] = "umbfyHeaderRow",
        ["headerLogo"] = "umbfyHeaderLogo",
        ["headerMenu"] = "umbfyHeaderMenu",
        ["headerLinks"] = "umbfyHeaderLinks",
        ["headerButtons"] = "umbfyHeaderButtons",
        ["headerContact"] = "umbfyHeaderContact",
        ["headerSocial"] = "umbfyHeaderSocial",
        ["headerText"] = "umbfyHeaderText",
        ["headerSearch"] = "umbfyHeaderSearch",
        ["headerLanguages"] = "umbfyHeaderLanguages",
    };

    private static readonly HashSet<string> BlockNodeKeys = new(StringComparer.Ordinal) { "type", "settings", "areas" };

    private readonly IBlueprintSchema _schema;
    private readonly BlueprintReferences _refs;
    private readonly Func<Guid> _newKey;

    public BlueprintValueConverter(IBlueprintSchema schema, BlueprintReferences refs, Func<Guid>? newKey = null)
    {
        _schema = schema;
        _refs = refs;
        _newKey = newKey ?? Guid.NewGuid;
    }

    /// <summary>Value for <c>IContent.SetValue</c>: strings, numbers, booleans, dates or serialized JSON.</summary>
    public object? DocumentValue(BlueprintProperty property, JsonNode? value)
    {
        if (property.EditorAlias == DateTimeEditor)
        {
            return ResolveDate(value);
        }

        if (property.EditorAlias == DateTimeWithTimeZoneEditor)
        {
            return Moment(value) is { } at ? Components.Marketing.CountdownDate.PickerJson(at) : null;
        }

        JsonNode? stored = Convert(property, value);
        return stored switch
        {
            null => null,
            JsonValue v when v.TryGetValue(out string? s) => s,
            JsonValue v when v.TryGetValue(out bool b) => b,
            JsonValue v when v.TryGetValue(out int i) => i,
            JsonValue v when v.TryGetValue(out decimal d) => d,
            _ => stored.ToJsonString(),
        };
    }

    /// <summary>Value inside block JSON (element <c>values[].value</c>).</summary>
    public JsonNode? ElementValue(BlueprintProperty property, JsonNode? value) => property.EditorAlias switch
    {
        DateTimeEditor => ResolveDate(value)?.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
        // A string, also inside blocks: Umbraco's value converter for this editor reads only JSON text.
        DateTimeWithTimeZoneEditor => Moment(value) is { } at ? JsonValue.Create(Components.Marketing.CountdownDate.PickerJson(at)) : null,
        _ => Convert(property, value),
    };

    /// <summary>Kits give a moment as ISO text ("2030-06-15T09:00:00Z") or as the picker's value.</summary>
    private static DateTimeOffset? Moment(JsonNode? value) => value switch
    {
        JsonObject picked => Components.Marketing.CountdownDate.Parse(picked.ToJsonString()),
        JsonValue text when text.TryGetValue(out string? iso) => Components.Marketing.CountdownDate.Parse(iso),
        _ => null,
    };

    private JsonNode? Convert(BlueprintProperty property, JsonNode? value)
    {
        if (value is null)
        {
            return null;
        }

        return property.EditorAlias switch
        {
            RichText => new JsonObject { ["markup"] = Text(value), ["blocks"] = null },
            MediaPicker => MediaItems(value),
            MultiUrlPicker => Links(value),
            ContentPicker => PageUdi(Text(value)),
            // Stored format: comma-separated document UDIs.
            MultiNodeTreePicker => Nodes(value),
            // Stored format (what the backoffice saves after FromEditor): a JSON string holding the array.
            Dropdown => JsonValue.Create((value is JsonArray array ? (JsonArray)array.DeepClone() : new JsonArray(Text(value))).ToJsonString()),
            Boolean => value is JsonValue b && b.TryGetValue(out bool flag) ? flag : string.Equals(Text(value), "true", StringComparison.OrdinalIgnoreCase),
            Integer or Decimal => value.DeepClone(),
            BlockList => value is JsonArray items ? BuildList(property, items) : null,
            BlockGrid => value is JsonArray blocks ? BuildGrid(property, blocks) : null,
            PlainJson => value switch
            {
                JsonObject obj => StyleValue(obj),
                // A plain-text heading: {{siteName}} is replaced as in every other text.
                JsonValue text when text.TryGetValue(out string? s) => JsonValue.Create(ReplaceTokens(s)),
                _ => value.DeepClone(),
            },
            // Text editors (TextBox / TextArea / Description): kits may pass a string array
            // (e.g. pricing plan features). Join as one line per item — never persist List.ToString().
            _ => TextOrJson(value),
        };
    }

    private JsonNode? TextOrJson(JsonNode? value) =>
        value switch
        {
            null => null,
            JsonValue => Text(value),
            JsonArray array when array.All(n => n is null || n is JsonValue) =>
                string.Join('\n', array.Select(Text).Where(s => s.Length > 0)),
            _ => value.DeepClone(),
        };

    // ------------------------------------------------------------------ blocks

    /// <summary>Builds a Block Grid value from blueprint block nodes.</summary>
    public JsonObject BuildGrid(BlueprintProperty grid, JsonArray blocks)
    {
        BlockData data = new();
        JsonArray layout = [];
        foreach (JsonObject node in blocks.OfType<JsonObject>())
        {
            if (GridItem(grid, node, data) is { } item)
            {
                layout.Add(item);
            }
        }

        return data.ToValue("Umbraco.BlockGrid", layout);
    }

    /// <summary>Builds a Block List value; items may omit "type" when the list allows one element type.</summary>
    public JsonObject BuildList(BlueprintProperty list, JsonArray items)
    {
        BlockData data = new();
        JsonArray layout = [];
        foreach (JsonObject node in items.OfType<JsonObject>())
        {
            BlueprintContentType? element = ResolveElement(node, list.AllowedElementKeys);
            if (element is null)
            {
                _refs.Warnings.Add($"Skipped a list item in '{list.Alias}': unknown or disallowed block type '{(string?)node["type"]}'.");
                continue;
            }

            Guid contentKey = AddElement(element, Expand(element.Alias, node), data.Content);
            JsonObject entry = new() { ["contentKey"] = contentKey.ToString() };
            if (node["settings"] is JsonObject settings && _schema.Get(element.Alias + "Settings") is { } settingsType)
            {
                entry["settingsKey"] = AddElement(settingsType, settings, data.Settings).ToString();
            }

            layout.Add(entry);
        }

        return data.ToValue("Umbraco.BlockList", layout);
    }

    private JsonObject? GridItem(BlueprintProperty grid, JsonObject node, BlockData data)
    {
        BlueprintContentType? element = ResolveElement(node, grid.GridBlocks.Keys.ToArray());
        if (element is null || !grid.GridBlocks.TryGetValue(element.Key, out BlueprintGridBlock? config))
        {
            _refs.Warnings.Add($"Skipped block '{(string?)node["type"]}': it is not available in the page grid.");
            return null;
        }

        Guid contentKey = AddElement(element, Expand(element.Alias, node), data.Content);
        JsonObject item = new()
        {
            ["contentKey"] = contentKey.ToString(),
            ["columnSpan"] = 12,
            ["rowSpan"] = 1,
        };

        if (node["settings"] is JsonObject settings && config.SettingsKey is { } settingsKey && _schema.Get(settingsKey) is { } settingsType)
        {
            item["settingsKey"] = AddElement(settingsType, settings, data.Settings).ToString();
        }

        JsonArray areas = [];
        if (node["areas"] is JsonObject areaNodes)
        {
            foreach ((string alias, JsonNode? children) in areaNodes)
            {
                if (!config.Areas.TryGetValue(alias, out Guid areaKey))
                {
                    _refs.Warnings.Add($"Block '{element.Alias}' has no area '{alias}'.");
                    continue;
                }

                JsonArray areaItems = [];
                foreach (JsonObject child in (children as JsonArray ?? []).OfType<JsonObject>())
                {
                    if (GridItem(grid, child, data) is { } childItem)
                    {
                        areaItems.Add(childItem);
                    }
                }

                areas.Add(new JsonObject { ["key"] = areaKey.ToString(), ["items"] = areaItems });
            }
        }

        item["areas"] = areas;
        return item;
    }

    private BlueprintContentType? ResolveElement(JsonObject node, IReadOnlyCollection<Guid> allowed)
    {
        string? type = (string?)node["type"];
        if (type is null)
        {
            return allowed.Count == 1 ? _schema.Get(allowed.First()) : null;
        }

        string alias = BlockTypes.TryGetValue(type, out string? mapped) ? mapped : type;
        BlueprintContentType? element = _schema.Get(alias);
        return element is not null && (allowed.Count == 0 || allowed.Contains(element.Key)) ? element : null;
    }

    private Guid AddElement(BlueprintContentType element, JsonObject node, JsonArray target)
    {
        node = CurrentFields(element, node);
        Guid key = _newKey();
        JsonArray values = [];
        foreach ((string alias, JsonNode? raw) in node)
        {
            if (BlockNodeKeys.Contains(alias))
            {
                continue;
            }

            if (!element.Properties.TryGetValue(alias, out BlueprintProperty? property))
            {
                _refs.Warnings.Add($"'{element.Alias}' has no property '{alias}' (value skipped).");
                continue;
            }

            JsonNode? value = ElementValue(property, raw);
            if (value is not null)
            {
                values.Add(new JsonObject { ["alias"] = alias, ["value"] = value, ["culture"] = null, ["segment"] = null });
            }
        }

        target.Add(new JsonObject
        {
            ["contentTypeKey"] = element.Key.ToString(),
            ["key"] = key.ToString(),
            ["values"] = values,
        });
        return key;
    }

    /// <summary>
    /// Kit fields named after properties a section no longer has (they were retired once the Heading editor got its
    /// own eyebrow and the Hero its Media Source) map onto the current ones, so a fresh install imports them instead of
    /// skipping them: <c>eyebrow</c> (and <c>headingLevel</c>) go into the heading; <c>media</c> / <c>mediaUrl</c> /
    /// <c>videoUrl</c> / <c>mediaAlt</c> become the Media Source. A section that still has the old property keeps it.
    /// </summary>
    private JsonObject CurrentFields(BlueprintContentType element, JsonObject node)
    {
        bool Lacks(string alias) => node.ContainsKey(alias) && !element.Properties.ContainsKey(alias);
        bool moveEyebrow = Lacks("eyebrow") && element.Properties.ContainsKey("heading");
        bool moveLevel = Lacks("headingLevel") && element.Properties.ContainsKey("heading");
        bool moveMedia = element.Properties.ContainsKey("mediaSource") && !node.ContainsKey("mediaSource") &&
                         (Lacks("media") || Lacks("mediaUrl") || Lacks("videoUrl"));
        if (!moveEyebrow && !moveLevel && !moveMedia)
        {
            return node;
        }

        JsonObject result = (JsonObject)node.DeepClone();
        if (moveEyebrow || moveLevel)
        {
            JsonObject heading = result["heading"] switch
            {
                JsonObject existing => existing,
                { } plain => new JsonObject { ["text"] = Text(plain) },
                null => new JsonObject { ["text"] = string.Empty },
            };
            if (moveEyebrow && Text(result["eyebrow"]) is { Length: > 0 } eyebrow && Text(heading["eyebrow"]).Length == 0)
            {
                heading["eyebrow"] = eyebrow;
            }

            if (moveLevel && heading["element"] is null && Text(result["headingLevel"]).Trim().ToLowerInvariant() is { Length: > 0 } level)
            {
                string tag = level.Length == 1 && char.IsAsciiDigit(level[0]) ? "h" + level : level;
                if (Components.HeadingValue.Elements.Contains(tag))
                {
                    heading["element"] = tag;
                }
            }

            result["heading"] = heading;
            result.Remove("eyebrow");
            result.Remove("headingLevel");
        }

        if (moveMedia)
        {
            JsonObject source = new();
            string video = Text(result["videoUrl"]).Trim();
            string imageUrl = Text(result["mediaUrl"]).Trim();
            Guid? image = result["media"] is { } reference ? MediaKey(Text(reference)) : null;
            if (video.Length > 0)
            {
                source["kind"] = video.Contains("youtu", StringComparison.OrdinalIgnoreCase) ? "youtube"
                    : video.Contains("vimeo", StringComparison.OrdinalIgnoreCase) ? "vimeo" : "video";
                source["url"] = video;
                if (image is { } poster)
                {
                    source["posterKey"] = poster.ToString();
                }
                else if (imageUrl.Length > 0)
                {
                    source["posterUrl"] = imageUrl;
                }
            }
            else if (image is { } mediaKey)
            {
                source["kind"] = "image";
                source["mediaKey"] = mediaKey.ToString();
            }
            else if (imageUrl.Length > 0)
            {
                source["kind"] = "image";
                source["url"] = imageUrl;
            }

            if (source.Count > 0)
            {
                if (Text(result["mediaAlt"]).Trim() is { Length: > 0 } alt)
                {
                    source["alt"] = alt;
                }

                result["mediaSource"] = source;
            }

            foreach (string alias in new[] { "media", "mediaUrl", "videoUrl", "mediaAlt" })
            {
                if (!element.Properties.ContainsKey(alias))
                {
                    result.Remove(alias);
                }
            }
        }

        return result;
    }

    /// <summary>A <c>$media:</c> reference (or bare name) to the key of the media item the import created.</summary>
    private Guid? MediaKey(string reference)
    {
        string name = reference.StartsWith(BlueprintTokens.Media, StringComparison.Ordinal) ? reference[BlueprintTokens.Media.Length..] : reference;
        if (_refs.Media.TryGetValue(name, out Guid key))
        {
            return key;
        }

        _refs.Warnings.Add($"Unknown media '{reference}'.");
        return null;
    }

    /// <summary>Friendly shorthands for the most common list items and kit fields.</summary>
    private static JsonObject Expand(string elementAlias, JsonObject node)
    {
        switch (elementAlias)
        {
            case ButtonElement when node["link"] is null:
            {
                JsonObject link = new() { ["label"] = node["label"]?.DeepClone() };
                CopyIfPresent(node, link, "page", "url", "newTab");
                // The main button of a starter page is "Theme default", the Base Button the Theme designer edits, so a
                // theme's button colours reach a new site's buttons. Any other look is seeded as that look.
                string? look = (string?)node["style"];
                JsonObject style = look is null || string.Equals(look, "primary", StringComparison.OrdinalIgnoreCase)
                    ? new JsonObject { ["mode"] = "inherit" }
                    : new JsonObject { ["variant"] = look };
                if ((string?)node["size"] is { } size)
                {
                    style["size"] = size;
                }

                JsonObject expanded = new() { ["link"] = link, ["styleVariant"] = style };
                if ((string?)node["icon"] is { } icon)
                {
                    expanded["iconKey"] = icon;
                }

                return expanded;
            }

            case SocialLinkElement when node["link"] is null:
            {
                string platform = (string?)node["platform"] ?? "website";
                return new JsonObject
                {
                    ["platformId"] = platform,
                    ["link"] = new JsonObject
                    {
                        ["label"] = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(platform),
                        ["url"] = node["url"]?.DeepClone(),
                        ["newTab"] = true,
                    },
                };
            }

            // { "label": "Services", "page": "services", "children": [ ... ] }; no page or url = a heading
            // that only opens its submenu. Dropdown links with "isHeading": true are category headings.
            case MenuItemElement or MenuSubItemElement when node["link"] is null:
            {
                JsonObject expanded = new();
                CopyIfPresent(
                    node, expanded, "label", "description", "icon", "megaMenu", "children", "isHeading",
                    "megaColumns", "megaWidth", "featuredTitle", "featuredText", "featuredImage", "featuredLink");
                if (node["page"] is not null || node["url"] is not null)
                {
                    JsonObject link = new() { ["label"] = node["label"]?.DeepClone() };
                    CopyIfPresent(node, link, "page", "url", "newTab");
                    expanded["link"] = link;
                }

                return expanded;
            }

            // SK-08.13: kit-friendly aliases for marketing list items and a few blocks.
            case "umbfyFeatureItem" or "umbfyCardItem" or "umbfyStatisticItem":
            {
                JsonObject expanded = node.DeepClone().AsObject();
                Rename(expanded, "icon", "iconKey");
                return expanded;
            }

            case "umbfyTestimonialItem":
            {
                JsonObject expanded = node.DeepClone().AsObject();
                Rename(expanded, "name", "authorName");
                Rename(expanded, "organisation", "organization");
                Rename(expanded, "organizationName", "organization");
                return expanded;
            }

            case "umbfyLogoItem":
            {
                JsonObject expanded = node.DeepClone().AsObject();
                Rename(expanded, "name", "brandName");
                Rename(expanded, "brand", "brandName");
                return expanded;
            }

            case "umbfyPricingPlan":
            {
                JsonObject expanded = node.DeepClone().AsObject();
                Rename(expanded, "period", "billingPeriod");
                Rename(expanded, "currency", "currencyCode");
                return expanded;
            }

            case "umbfyFaqItem":
            {
                JsonObject expanded = node.DeepClone().AsObject();
                Rename(expanded, "open", "initiallyOpen");
                return expanded;
            }

            case "umbfyTabItem":
            {
                JsonObject expanded = node.DeepClone().AsObject();
                Rename(expanded, "body", "content");
                return expanded;
            }

            case "umbfyVideoEmbed":
            {
                JsonObject expanded = node.DeepClone().AsObject();
                Rename(expanded, "url", "sourceUrl");
                expanded.Remove("provider");
                return expanded;
            }

            case "umbfyTeamMember":
            {
                JsonObject expanded = node.DeepClone().AsObject();
                Rename(expanded, "title", "name");
                Rename(expanded, "image", "photo");
                return expanded;
            }

            case "umbfyStepItem":
            {
                JsonObject expanded = node.DeepClone().AsObject();
                Rename(expanded, "icon", "iconKey");
                Rename(expanded, "label", "stepLabel");
                return expanded;
            }

            case "umbfyCaseStudyItem":
            {
                JsonObject expanded = node.DeepClone().AsObject();
                Rename(expanded, "description", "summary");
                Rename(expanded, "media", "image");
                return expanded;
            }

            case "umbfyScheduleSession":
            {
                JsonObject expanded = node.DeepClone().AsObject();
                Rename(expanded, "photo", "speakerPhoto");
                return expanded;
            }

            default:
                return node;
        }
    }

    private static void Rename(JsonObject obj, string from, string to)
    {
        if (obj[to] is null && obj[from] is { } value)
        {
            obj[to] = value.DeepClone();
            obj.Remove(from);
        }
    }

    private static void CopyIfPresent(JsonObject from, JsonObject to, params string[] keys)
    {
        foreach (string key in keys)
        {
            if (from[key] is { } value)
            {
                to[key] = value.DeepClone();
            }
        }
    }

    // ------------------------------------------------------------------ simple editors

    private JsonArray MediaItems(JsonNode value)
    {
        JsonArray items = [];
        IEnumerable<string> refs = value is JsonArray array ? array.Select(Text) : [Text(value)];
        foreach (string reference in refs)
        {
            if (MediaKey(reference) is not { } mediaKey)
            {
                continue;
            }

            items.Add(new JsonObject
            {
                ["key"] = _newKey().ToString(),
                ["mediaKey"] = mediaKey.ToString(),
                ["crops"] = new JsonArray(),
                ["focalPoint"] = null,
            });
        }

        return items;
    }

    private JsonArray Links(JsonNode value)
    {
        JsonArray links = [];
        // Not a collection expression: it would be target-typed to JsonArray and re-parent the node.
        IEnumerable<JsonNode?> specs = value is JsonArray array ? array : new[] { value };
        foreach (JsonNode? spec in specs)
        {
            if (Link(spec) is { } link)
            {
                links.Add(link);
            }
        }

        return links;
    }

    private JsonObject? Link(JsonNode? spec)
    {
        string? label;
        string? pageRef = null;
        string? url = null;
        bool newTab = false;
        switch (spec)
        {
            case JsonValue v when v.TryGetValue(out string? text) && text.StartsWith(BlueprintTokens.Page, StringComparison.Ordinal):
                pageRef = text[BlueprintTokens.Page.Length..];
                label = null;
                break;
            case JsonObject obj:
                label = (string?)obj["label"] ?? (string?)obj["name"];
                pageRef = (string?)obj["page"];
                url = (string?)obj["url"];
                newTab = obj["newTab"] is JsonValue nt && nt.TryGetValue(out bool flag) && flag;
                break;
            default:
                return null;
        }

        if (pageRef is not null)
        {
            if (!_refs.Pages.TryGetValue(pageRef, out Guid key))
            {
                _refs.Warnings.Add($"Link to unknown page '{pageRef}' skipped.");
                return null;
            }

            return new JsonObject
            {
                ["name"] = ReplaceTokens(label) ?? _refs.PageNames.GetValueOrDefault(pageRef),
                ["target"] = newTab ? "_blank" : null,
                ["type"] = "document",
                ["unique"] = key.ToString(),
                ["udi"] = "umb://document/" + key.ToString("N"),
                ["url"] = null,
                ["queryString"] = null,
            };
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        string? query = null;
        int hash = url.IndexOf('#', StringComparison.Ordinal);
        if (url.StartsWith('#'))
        {
            query = url;
            url = string.Empty;
        }
        else if (hash > 0)
        {
            query = url[hash..];
            url = url[..hash];
        }

        return new JsonObject
        {
            ["name"] = ReplaceTokens(label),
            ["target"] = newTab ? "_blank" : null,
            ["type"] = "external",
            ["unique"] = null,
            ["udi"] = null,
            ["url"] = url,
            ["queryString"] = query,
        };
    }

    private JsonNode? PageUdi(string reference)
    {
        string key = reference.StartsWith(BlueprintTokens.Page, StringComparison.Ordinal) ? reference[BlueprintTokens.Page.Length..] : reference;
        if (_refs.Pages.TryGetValue(key, out Guid page))
        {
            return "umb://document/" + page.ToString("N");
        }

        _refs.Warnings.Add($"Unknown page '{reference}'.");
        return null;
    }

    /// <summary><c>"$settings:mainMenu"</c>, <c>"$page:about"</c> or an array of them.</summary>
    private JsonNode? Nodes(JsonNode value)
    {
        List<string> udis = [];
        IEnumerable<string> references = value is JsonArray array ? array.Select(Text) : [Text(value)];
        foreach (string reference in references.Where(r => r.Length > 0))
        {
            if (reference.StartsWith(BlueprintTokens.Settings, StringComparison.Ordinal))
            {
                string key = reference[BlueprintTokens.Settings.Length..];
                if (_refs.Settings.TryGetValue(key, out Guid node))
                {
                    udis.Add("umb://document/" + node.ToString("N"));
                }
                else
                {
                    _refs.Warnings.Add($"Unknown settings '{reference}'.");
                }
            }
            else if (PageUdi(reference) is JsonValue page && page.TryGetValue(out string? udi))
            {
                udis.Add(udi);
            }
        }

        return udis.Count == 0 ? null : JsonValue.Create(string.Join(',', udis));
    }

    /// <summary>The media fields of a style value (a background's image, phone image and video poster).</summary>
    private static readonly string[] StyleMediaKeys = ["mediaKey", "mobileMediaKey", "posterMediaKey"];

    private JsonObject StyleValue(JsonObject value)
    {
        JsonObject result = (JsonObject)value.DeepClone();
        result["schemaVersion"] ??= StarterKitSchemaVersions.PropertyEditorValue;
        result["mode"] ??= "preset";
        // A kit names its images ("$media:hero"); the stored value needs the key of the media item the import created,
        // or the whole background is unreadable (its media fields are GUIDs).
        foreach (string alias in StyleMediaKeys)
        {
            if (result[alias] is JsonValue reference && reference.TryGetValue(out string? text) &&
                text.StartsWith(BlueprintTokens.Media, StringComparison.Ordinal))
            {
                if (MediaKey(text) is { } key)
                {
                    result[alias] = key.ToString();
                }
                else
                {
                    result.Remove(alias);
                }
            }
        }

        return result;
    }

    private DateTime? ResolveDate(JsonNode? value)
    {
        string text = value is null ? string.Empty : Text(value);
        if (text.StartsWith(BlueprintTokens.Date, StringComparison.Ordinal) &&
            int.TryParse(text[BlueprintTokens.Date.Length..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int days))
        {
            return _refs.Today.AddDays(days);
        }

        return DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed) ? parsed : null;
    }

    private string Text(JsonNode? value) =>
        ReplaceTokens(value switch
        {
            null => null,
            JsonValue v when v.TryGetValue(out string? s) => s,
            _ => value.ToJsonString(),
        }) ?? string.Empty;

    private string? ReplaceTokens(string? text) =>
        text?.Replace(BlueprintTokens.SiteName, _refs.SiteName, StringComparison.Ordinal);

    private sealed class BlockData
    {
        public JsonArray Content { get; } = [];

        public JsonArray Settings { get; } = [];

        public JsonObject ToValue(string layoutAlias, JsonArray layout) => new()
        {
            ["layout"] = new JsonObject { [layoutAlias] = layout },
            ["contentData"] = Content,
            ["settingsData"] = Settings,
            ["expose"] = new JsonArray(Content
                .OfType<JsonObject>()
                .Select(c => (JsonNode)new JsonObject { ["contentKey"] = c["key"]!.DeepClone(), ["culture"] = null, ["segment"] = null })
                .ToArray()),
        };
    }
}
