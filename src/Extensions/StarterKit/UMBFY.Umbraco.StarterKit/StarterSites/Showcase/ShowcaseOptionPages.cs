using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Design;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

namespace UMBFY.Umbraco.StarterKit.StarterSites.Showcase;

/// <summary>
/// One example on an options page: what it is called, where an editor finds it, and the values it adds to the
/// component's demonstration block. A null <paramref name="Variant"/> keeps the component's default style.
/// </summary>
internal sealed record ShowcaseExample(
    string Heading,
    string Where,
    JsonObject? Settings = null,
    JsonObject? Content = null,
    string? Variant = null);

/// <summary>A page of examples under a component's own page.</summary>
internal sealed record ShowcaseOptionPage(string Suffix, string Name, string Summary, IReadOnlyList<ShowcaseExample> Examples);

/// <summary>
/// Every option of every component, one example each (<c>UMBFY:StarterKit:Showcase:AllOptions</c>). The component's
/// own page shows its styles; these pages show what can be changed on a style. Options are shown one at a time, except
/// where two are known to meet on one surface (a panel look on each kind of background): every combination of every
/// option would be millions of blocks and show nothing new.
/// </summary>
internal static class ShowcaseOptionPages
{
    private const string Photo = "$media:hero";

    /// <summary>A short, silent loop made for the package, so a video can be shown without an outside service.</summary>
    internal static readonly BlueprintMedia Clip =
        new("showcase-motion", "motion.webm", "Showcase background video", null, new Dictionary<string, string>());

    private const string Video = "$media:showcase-motion";

    /// <summary>Settings elements with no Background, Design or spacing of their own.</summary>
    private static readonly HashSet<string> WithoutAppearance = new(StringComparer.OrdinalIgnoreCase)
    {
        ComponentSchemaAliases.HeroSliderSettings,
        SiteBuilderAliases.ImageBlockSettings,
    };

    private static readonly string[] Shapes = ["auto", "16-9", "4-3", "3-2", "1-1", "3-4", "21-9"];

    /// <summary>
    /// The choices that belong to one component: field, label, whether it is a setting (else content), and its values.
    /// Values that show nothing on the page (structured data, hide when ended) are left out.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, (string Field, string Label, bool Setting, object[] Values)[]> Choices =
        new Dictionary<string, (string, string, bool, object[])[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["umbfyHero"] = [("heroHeight", "Height", true, ["small", "medium", "large", "viewport"])],
            ["umbfyTwoColumns"] =
            [
                ("ratio", "Column Widths", true, ["50-50", "33-67", "67-33", "25-75", "75-25"]),
                ("verticalAlign", "Vertical Alignment", true, ["start", "center", "end", "stretch"]),
                ("reverseOnMobile", "Reverse on Mobile", true, [true]),
            ],
            ["umbfyThreeColumns"] = [("verticalAlign", "Vertical Alignment", true, ["start", "center", "end", "stretch"])],
            ["umbfyCodeBlock"] = [("wrapLines", "Wrap Lines", true, [true]), ("lineNumbers", "Line Numbers", false, [true, false])],
            ["umbfyContentMedia"] = [("mediaWidth", "Media Width", true, ["narrow", "default", "wide", "full"])],
            ["umbfyImage"] = [("aspectRatio", "Shape", false, [.. Shapes]), ("rounded", "Rounded Corners", false, [true])],
            ["umbfyFaq"] = [("allowMultipleOpen", "Allow Multiple Open", false, [true, false])],
            ["umbfyIconList"] = [("iconStyle", "Icon Style", true, ["plain", "circle", "square"])],
            ["umbfyRelatedContent"] =
            [
                ("hideImages", "Hide Images", false, [true]), ("hideDates", "Hide Dates", false, [true]),
                ("hideExcerpts", "Hide Excerpts", false, [true]),
                ("sortOrder", "Sort Order", false, ["newest", "oldest", "title", "tree"]),
            ],
            ["umbfySiteMap"] = [("depth", "Depth", false, ["1", "2", "3", "4", "all"]), ("showDescriptions", "Show Descriptions", false, [true])],
            ["umbfyStatistics"] = [("countUp", "Count Up", true, [true])],
            ["umbfyLogoCloud"] =
                [("logoColour", "Logo Colour", true, ["greyscale", "colour", "mono"]), ("logoSize", "Logo Size", true, ["small", "medium", "large"])],
            ["umbfyTeam"] = [("photoShape", "Photo Shape", true, ["square", "portrait", "round"])],
            ["umbfyPricing"] = [("startOnYearly", "Start on Yearly", false, [true])],
            ["umbfyCountdown"] = [("units", "Units", false, ["all", "no-seconds", "days-hours", "days"])],
            ["umbfyContactForm"] =
            [
                ("showPhone", "Show Phone", false, [true]), ("showCompany", "Show Company", false, [true]), ("showSubject", "Show Subject", false, [true]),
            ],
            ["umbfyNewsletterSignup"] = [("nameFields", "Name Fields", false, ["No name", "First name", "First and last name"])],
            ["umbfyImageGallery"] =
                [("imageShape", "Image Shape", true, [.. Shapes]), ("enableLightbox", "Open Images Larger", false, [true, false])],
            ["umbfyInstagramFeed"] = [("imageShape", "Image Shape", true, [.. Shapes])],
            ["umbfyVideoEmbed"] = [("aspectRatio", "Shape", false, ["16:9", "4:3", "1:1", "21:9", "9:16"])],
            ["umbfyMap"] =
            [
                ("mapZoom", "Zoom", true, ["street", "neighbourhood", "city", "region"]), ("mapHeight", "Height", true, ["short", "medium", "tall"]),
                ("mapLoad", "Loading", true, ["click", "auto"]), ("showDirections", "Show Directions", false, [true, false]),
            ],
            ["umbfyEmbed"] =
                [("embedSize", "Size", true, ["16-9", "4-3", "1-1", "21-9", "short", "medium", "tall"]), ("embedLoad", "Loading", true, ["click", "auto"])],
            ["umbfyHtmlEmbed"] =
                [("embedSize", "Size", true, ["auto", "16-9", "4-3", "1-1", "21-9", "short", "medium", "tall"]), ("embedLoad", "Loading", true, ["click", "auto"])],
        };

    /// <summary>The Design choices that change what a visitor sees when the page is open; the panel ones sit on a Card.</summary>
    private static readonly (string Option, string Label, bool OnCard)[] DesignChoices =
    [
        (nameof(ComponentDesign.Border), "Border", true),
        (nameof(ComponentDesign.Radius), "Corners", true),
        (nameof(ComponentDesign.Shadow), "Shadow", true),
        (nameof(ComponentDesign.Margin), "Space Around", false),
        (nameof(ComponentDesign.Density), "Density", false),
        (nameof(ComponentDesign.ColumnGap), "Column Gap", false),
        (nameof(ComponentDesign.Hover), "Hover", false),
        (nameof(ComponentDesign.Overlap), "Position", true),
        (nameof(ComponentDesign.Animation), "Animation", false),
    ];

    /// <summary>The option pages of one component, in the order an editor meets them.</summary>
    public static IEnumerable<ShowcaseOptionPage> For(IComponentDescriptor component)
    {
        if (component.Id == StarterKitConstants.HeroSliderComponentId)
        {
            yield return new("settings", "controls and automatic change", "Every style with each kind of controls, and changing by itself.", [.. Slider(component)]);
            yield break;
        }

        if (component.Id == StarterKitConstants.HeroComponentId)
        {
            yield return new("media", "pictures and video", "Every style that shows media, with a picture, a video file, YouTube and Vimeo.", [.. HeroMedia()]);
        }

        bool appearance = !WithoutAppearance.Contains(component.SettingsElementAlias);
        if (appearance)
        {
            yield return new("backgrounds", "backgrounds and looks", "Every kind of background, and every panel look on a light, dark, coloured and photo background.", [.. Backgrounds(component)]);
        }

        ShowcaseExample[] settings = [.. Settings(component, appearance)];
        if (settings.Length > 0)
        {
            yield return new("settings", "settings and motion", "Each setting of this component, one value at a time.", settings);
        }
    }

    private static IEnumerable<ShowcaseExample> Slider(IComponentDescriptor component)
    {
        foreach (ComponentVariant variant in component.SupportedVariants)
        {
            foreach (string controls in HeroSliderLayout.ControlChoices)
            {
                yield return new($"{variant.Name}: {controls}", "Design › Controls",
                    new JsonObject { [SiteBuilderAliases.HeroSliderControls] = controls }, Variant: variant.Id);
            }

            yield return new($"{variant.Name}: changes every 5 seconds", "Design › Change Slides Automatically",
                new JsonObject { [SiteBuilderAliases.HeroSliderAutoplay] = "5" }, Variant: variant.Id);
        }
    }

    private static IEnumerable<ShowcaseExample> HeroMedia()
    {
        (string Name, JsonObject Value)[] sources =
        [
            ("picture", new JsonObject { ["kind"] = "image", ["mediaKey"] = Photo, ["alt"] = "Demonstration photo" }),
            ("video file", new JsonObject { ["kind"] = "video", ["mediaKey"] = Video, ["posterKey"] = Photo }),
            ("YouTube", new JsonObject { ["kind"] = "youtube", ["url"] = "https://www.youtube.com/watch?v=aqz-KE-bpKQ" }),
            ("Vimeo", new JsonObject { ["kind"] = "vimeo", ["url"] = "https://vimeo.com/76979871" }),
        ];
        foreach (string variant in new[] { "split-left", "split-right", "background", "video", "app-mock", "showcase" })
        {
            foreach ((string name, JsonObject value) in sources)
            {
                yield return new($"{variant}: {name}", "Content › Media", Content: new JsonObject { ["mediaSource"] = value.DeepClone() }, Variant: variant);
            }
        }
    }

    private static IEnumerable<ShowcaseExample> Backgrounds(IComponentDescriptor component)
    {
        // A Hero paints its own photo or none, so its backgrounds are shown with and without one.
        string?[] variants = component.Id == StarterKitConstants.HeroComponentId ? ["centered", "split-left", "background"] : [null];
        foreach (string? variant in variants)
        {
            string on = variant is null ? string.Empty : variant + ": ";
            foreach ((string name, JsonObject background) in AllBackgrounds())
            {
                yield return new(on + name, "Design › Background", new JsonObject { ["background"] = background }, Variant: variant);
            }

            foreach (string look in ComponentDesign.Choices[nameof(ComponentDesign.Preset)])
            {
                foreach ((string name, JsonObject? background) in LookBackgrounds())
                {
                    JsonObject settings = new() { [SiteBuilderAliases.ComponentDesign] = new JsonObject { ["preset"] = look } };
                    if (background is not null)
                    {
                        settings["background"] = background;
                    }

                    yield return new($"{on}{look} on {name}", "Design › Design & Motion", settings, Variant: variant);
                }
            }
        }

        // A Hero's Background paints its card already.
        if (component.Id != StarterKitConstants.HeroComponentId)
        {
            foreach (ShowcaseExample example in CardBackgrounds())
            {
                yield return example;
            }
        }
    }

    /// <summary>A card with a background of its own, on the page and on bands that need the other text colour.</summary>
    private static IEnumerable<ShowcaseExample> CardBackgrounds()
    {
        JsonObject photo = Background("media", ("mediaKey", Photo), ("schemeId", "dark"), ("overlayOpacity", 0.7));
        JsonObject video = Background("video", ("mediaKey", Video), ("posterMediaKey", Photo), ("overlayOpacity", 0.6));
        (string Name, JsonObject Card, JsonObject? Band, string? Look)[] examples =
        [
            ("brand", Scheme("brand"), null, null),
            ("dark", Scheme("dark"), null, "elevated"),
            ("light colour", Background("custom", ("customColor", "#FDE68A")), null, null),
            ("dark colour", Background("custom", ("customColor", "#123456")), null, null),
            ("gradient", Gradient("brand", "accent", "brand"), null, null),
            ("photo", photo, null, "elevated"),
            ("light photo", Background("media", ("mediaKey", Photo), ("schemeId", "surface"), ("overlayOpacity", 0.85)), null, "outlined"),
            ("video", video, null, null),
            ("photo on a muted band", photo, Scheme("muted"), null),
            ("light colour on a dark band", Background("custom", ("customColor", "#FDE68A")), Scheme("dark"), null),
            ("surface on a gradient", Scheme("surface"), Gradient("brand", "accent", "brand"), "elevated"),
            ("brand on a photo", Scheme("brand"), photo, null),
            ("surface on a video", Scheme("surface"), video, null),
        ];
        foreach ((string name, JsonObject card, JsonObject? band, string? look) in examples)
        {
            JsonObject settings = new() { [SiteBuilderAliases.CardBackground] = card.DeepClone() };
            if (band is not null)
            {
                settings["background"] = band.DeepClone();
            }

            if (look is not null)
            {
                settings[SiteBuilderAliases.ComponentDesign] = new JsonObject { ["preset"] = look };
            }

            yield return new("Card background: " + name, "Design › Card Background", settings);
        }
    }

    private static IEnumerable<(string Name, JsonObject Value)> AllBackgrounds()
    {
        foreach ((string id, string name) in ColorSchemes.BuiltIn)
        {
            yield return ("colour scheme " + name, Scheme(id));
        }

        yield return ("dark gradient", Gradient("brand", "accent", "brand"));
        yield return ("light gradient", Gradient("surface", "muted", "surface"));
        yield return ("dark colour", Background("custom", ("customColor", "#123456")));
        yield return ("light colour", Background("custom", ("customColor", "#FDE68A")));
        yield return ("photo with a dark layer", Background("media", ("mediaKey", Photo), ("schemeId", "dark"), ("overlayOpacity", 0.7)));
        yield return ("photo with a light layer", Background("media", ("mediaKey", Photo), ("schemeId", "surface"), ("overlayOpacity", 0.85)));
        yield return ("video", Background("video", ("mediaKey", Video), ("posterMediaKey", Photo), ("overlayOpacity", 0.6)));
        yield return ("transparent", Background("transparent"));
    }

    private static IEnumerable<(string Name, JsonObject? Value)> LookBackgrounds()
    {
        yield return ("the page", null);
        yield return ("a light colour", Background("custom", ("customColor", "#FDE68A")));
        yield return ("dark", Scheme("dark"));
        yield return ("brand", Scheme("brand"));
        yield return ("a gradient", Gradient("brand", "accent", "brand"));
        yield return ("a photo", Background("media", ("mediaKey", Photo), ("schemeId", "dark"), ("overlayOpacity", 0.7)));
        yield return ("a video", Background("video", ("mediaKey", Video), ("posterMediaKey", Photo), ("overlayOpacity", 0.6)));
    }

    private static IEnumerable<ShowcaseExample> Settings(IComponentDescriptor component, bool appearance)
    {
        if (Choices.TryGetValue(component.ContentElementAlias, out (string Field, string Label, bool Setting, object[] Values)[]? own))
        {
            foreach ((string field, string label, bool setting, object[] values) in own)
            {
                foreach (object value in values)
                {
                    JsonObject patch = new() { [field] = value is bool flag ? flag : (string)value };
                    yield return new($"{label}: {(value is bool on ? on ? "on" : "off" : value)}", (setting ? "Settings › " : "Content › ") + label,
                        setting ? patch : null, setting ? null : patch);
                }
            }
        }

        if (!appearance)
        {
            yield break;
        }

        foreach (string align in new[] { "start", "center", "end" })
        {
            yield return new("Text alignment: " + align, "Design › Layout", Alignment("textAlignment", align));
        }

        foreach (string width in new[] { "narrow", "default", "wide", "extra-wide", "full" })
        {
            yield return new("Width: " + width, "Design › Layout", Alignment("containerWidth", width));
        }

        foreach (string spacing in new[] { "none", "compact", "comfortable", "spacious", "extra-spacious" })
        {
            yield return new("Padding: " + spacing, "Design › Padding", new JsonObject { ["spacing"] = new JsonObject { ["mode"] = "preset", ["preset"] = spacing }, ["background"] = Scheme("muted") });
        }

        string[] unused = ComponentDesign.Unused.TryGetValue(component.ContentElementAlias, out (Guid, string[] Options) none) ? none.Options : [];
        foreach ((string option, string label, bool onCard) in DesignChoices.Where(c => !unused.Contains(c.Option)))
        {
            // Columns show in a style that has them: a Hero, CTA Banner or Tabs is one column by default.
            string? variant = option == nameof(ComponentDesign.ColumnGap) ? ColumnsVariant(component.Id) : null;
            string field = char.ToLowerInvariant(option[0]) + option[1..];
            foreach (string value in ComponentDesign.Choices[option].Where(v => v != "none"))
            {
                JsonObject design = new() { [field] = value };
                if (onCard)
                {
                    design["preset"] = "card";
                }

                JsonObject settings = new() { [SiteBuilderAliases.ComponentDesign] = design };
                if (onCard)
                {
                    settings["background"] = Scheme("muted");
                }

                yield return new($"{label}: {value}", "Design › Design & Motion", settings, Variant: variant);
            }
        }
    }

    private static string? ColumnsVariant(string componentId) => componentId switch
    {
        StarterKitConstants.HeroComponentId => "split-left",
        StarterKitConstants.CtaBannerComponentId => "split",
        StarterKitConstants.TabsComponentId => "vertical",
        _ => null,
    };

    private static JsonObject Alignment(string field, string value) =>
        new() { ["alignment"] = new JsonObject { [field] = value }, ["background"] = Scheme("muted") };

    private static JsonObject Scheme(string id) => Background("scheme", ("schemeId", id));

    private static JsonObject Gradient(string from, string to, string scheme)
    {
        JsonObject background = Background("gradient", ("schemeId", scheme));
        background["gradient"] = new JsonObject { ["from"] = from, ["to"] = to, ["angle"] = 120 };
        return background;
    }

    private static JsonObject Background(string kind, params (string Key, object Value)[] values)
    {
        JsonObject background = new() { ["mode"] = "preset", ["kind"] = kind };
        foreach ((string key, object value) in values)
        {
            background[key] = value is double number ? number : (string)value;
        }

        return background;
    }
}
