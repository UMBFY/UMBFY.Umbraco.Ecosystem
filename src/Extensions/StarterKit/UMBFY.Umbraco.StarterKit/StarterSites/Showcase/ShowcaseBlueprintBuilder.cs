using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.SiteBuilder;

namespace UMBFY.Umbraco.StarterKit.StarterSites.Showcase;

/// <summary>Builds the Component Showcase from the component registry. No database access.</summary>
public interface IShowcaseBlueprintBuilder
{
    /// <summary>What the showcase would create for a site, and the acceptance result for every component.</summary>
    ShowcasePlan Build();
}

/// <summary>
/// The showcase is generated, never hand-kept: it walks <see cref="IComponentRegistry"/>, so a component added to
/// the registry appears without anyone editing a list, and a variant added to a descriptor appears on that
/// component's page. Demonstration content is harvested from the starter sites the package already ships, which
/// means the copy is realistic, the shapes are known-good for
/// <see cref="BlueprintValueConverter"/>, and the images are the same packaged, theme-coloured SVGs — no lorem
/// ipsum, no external service, no second inventory to go stale.
/// </summary>
public sealed class ShowcaseBlueprintBuilder : IShowcaseBlueprintBuilder
{
    /// <summary>Page ref of the showcase index; also where a harvested link that would dangle is pointed.</summary>
    public const string IndexRef = "showcase";

    /// <summary>
    /// Settings elements that carry no <c>variant</c> property: their component's look is chosen with other
    /// settings (a column ratio, a section background), so writing a variant would be silently dropped. Their
    /// non-default variants are reported as gaps rather than shown as if they had been applied.
    /// </summary>
    private static readonly HashSet<string> SettingsWithoutVariant = new(StringComparer.OrdinalIgnoreCase)
    {
        SiteBuilderAliases.SectionBlockSettings,
        SiteBuilderAliases.TwoColumnsSettings,
        SiteBuilderAliases.ThreeColumnsSettings,
        SiteBuilderAliases.ImageBlockSettings,
        SiteBuilderAliases.SearchResultsSettings,
    };

    /// <summary>
    /// Components whose look is stored in a setting of their own instead of a variant id, with the setting and
    /// the value each registry variant maps to. #265 reconciled the two: a variant listed here is written to
    /// that setting, so the showcase really does demonstrate it rather than reporting it as a gap.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, (string Property, IReadOnlyDictionary<string, string> Values)> VariantSettings =
        new Dictionary<string, (string, IReadOnlyDictionary<string, string>)>(StringComparer.OrdinalIgnoreCase)
        {
            // The renderer's own ratio → variant pairs, the other way round, so the two cannot drift apart.
            [SiteBuilderAliases.TwoColumnsSettings] = ("ratio", SiteBuilder.Rendering.LayoutBlockMapper.RatioVariants
                .ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase)),
        };

    /// <summary>
    /// Variants whose demonstration comes from a different block type than the component's own. The registry
    /// has one Columns component covering both column blocks, so its three-column design is shown with a
    /// harvested Three Columns block. #265.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> VariantFixtures =
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
        {
            [StarterKitConstants.ColumnsComponentId] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["three-equal"] = "threeColumns",
            },
        };

    /// <summary>
    /// Content values the showcase sets on every variant of a component, so a shipped feature the harvested
    /// fixture happens to leave switched off is still demonstrated. The gallery's lightbox is the case that
    /// prompted this: no starter site turns it on, so nothing showed the zoom (#268).
    /// </summary>
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, bool>> ContentFlags =
        new Dictionary<string, IReadOnlyDictionary<string, bool>>(StringComparer.OrdinalIgnoreCase)
        {
            [StarterKitConstants.ImageGalleryComponentId] = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
            {
                ["enableLightbox"] = true,
            },
        };

    /// <summary>Registry categories that are site chrome rather than page blocks.</summary>
    private static readonly HashSet<string> ChromeCategories = new(StringComparer.OrdinalIgnoreCase) { "navigation" };

    /// <summary>Order the categories are shown in; anything new is appended alphabetically.</summary>
    private static readonly string[] CategoryOrder =
        ["heroes", "content", "layout", "features", "cards", "media", "cta", "navigation"];

    private static readonly IReadOnlyDictionary<string, string> CategoryNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["heroes"] = "Heroes",
        ["content"] = "Content and typography",
        ["layout"] = "Layout and containers",
        ["features"] = "Features",
        ["cards"] = "Cards and listings",
        ["media"] = "Media and galleries",
        ["cta"] = "CTA and marketing",
        ["navigation"] = "Navigation and branding",
    };

    private readonly IComponentRegistry _registry;
    private readonly IStarterSiteCatalog _catalog;

    private readonly bool _allOptions;

    public ShowcaseBlueprintBuilder(
        IComponentRegistry registry,
        IStarterSiteCatalog catalog,
        Microsoft.Extensions.Options.IOptions<Core.StarterKitOptions>? options = null)
    {
        _allOptions = options?.Value.Showcase.AllOptions ?? false;
        _registry = registry;
        _catalog = catalog;
    }

    public ShowcasePlan Build()
    {
        Dictionary<string, (string Type, JsonObject Block)> fixtures = HarvestFixtures();
        List<ShowcaseCase> cases = [];
        List<BlueprintPage> categoryPages = [];
        HashSet<string> mediaRefs = new(StringComparer.Ordinal);

        foreach (IGrouping<string, IComponentDescriptor> group in _registry.GetAll()
                     .GroupBy(c => c.Category, StringComparer.OrdinalIgnoreCase)
                     .OrderBy(g => Rank(g.Key))
                     .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            List<BlueprintPage> componentPages = [];
            foreach (IComponentDescriptor component in group.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
            {
                string? blockType = BlockTypeOf(component);
                if (blockType is null || !fixtures.TryGetValue(blockType, out (string Type, JsonObject Block) fixture))
                {
                    cases.Add(new ShowcaseCase(component.Id, component.Name, group.Key, null, false, false, GapFor(component, blockType)));
                    continue;
                }

                componentPages.Add(ComponentPage(component, fixture.Block, fixtures, cases, mediaRefs));
            }

            if (componentPages.Count == 0)
            {
                continue;
            }

            categoryPages.Add(CategoryPage(group.Key, componentPages));
        }

        BlueprintPage index = Page(
            IndexRef,
            "Component Showcase",
            "Every component this website can use, with each of its built-in designs. Open one, see how it is "
            + "built, change it, and rebuild it on a page of your own. These pages are hidden from search engines "
            + "and left out of the sitemap, and you can remove them whenever you like.",
            [IntroBlock("Every component, every built-in design. Open one to see how it is built."), SiteMapBlock(IndexRef, "2")],
            [ShowcaseDesignSystemPages.Build(mediaRefs), .. categoryPages]);

        return new ShowcasePlan([index], Media(mediaRefs), cases);
    }

    // ---------------------------------------------------------------- pages

    private BlueprintPage CategoryPage(string category, IReadOnlyList<BlueprintPage> children) =>
        Page(
            Ref("showcase", category),
            CategoryNames.TryGetValue(category, out string? name) ? name : Title(category),
            $"The {(CategoryNames.TryGetValue(category, out string? n) ? n.ToLowerInvariant() : category)} components.",
            [SiteMapBlock(Ref("showcase", category), "all")],
            children);

    private BlueprintPage ComponentPage(
        IComponentDescriptor component,
        JsonObject fixture,
        IReadOnlyDictionary<string, (string Type, JsonObject Block)> fixtures,
        List<ShowcaseCase> cases,
        HashSet<string> mediaRefs)
    {
        JsonArray blocks = [IntroBlock(component.Description)];

        bool storesVariant = !SettingsWithoutVariant.Contains(component.SettingsElementAlias);
        VariantSettings.TryGetValue(component.SettingsElementAlias, out (string Property, IReadOnlyDictionary<string, string> Values) setting);
        foreach (ComponentVariant variant in component.SupportedVariants)
        {
            bool isDefault = string.Equals(variant.Id, component.DefaultVariantId, StringComparison.OrdinalIgnoreCase);
            JsonObject source = fixture;
            if (VariantFixtures.TryGetValue(component.Id, out IReadOnlyDictionary<string, string>? byVariant)
                && byVariant.TryGetValue(variant.Id, out string? fixtureType)
                && fixtures.TryGetValue(fixtureType, out (string Type, JsonObject Block) other))
            {
                source = other.Block;
            }

            (string Property, string Value)? override_ = null;
            if (!storesVariant && setting.Property is not null && setting.Values.TryGetValue(variant.Id, out string? value))
            {
                override_ = (setting.Property, value);
            }

            if (!storesVariant && override_ is null && ReferenceEquals(source, fixture) && !isDefault)
            {
                cases.Add(new ShowcaseCase(component.Id, component.Name, component.Category, variant.Id, false, false, ShowcaseGaps.VariantNotStored));
                continue;
            }

            blocks.Add(TextBlock(
                isDefault ? variant.Name + " (default)" : variant.Name,
                variant.Description,
                storesVariant ? variant.Id : override_?.Value,
                storesVariant || override_ is null ? "Style" : "Column Widths"));
            blocks.Add(VariantBlock(source, storesVariant ? variant.Id : null, mediaRefs, override_, component.Id));
            cases.Add(new ShowcaseCase(component.Id, component.Name, component.Category, variant.Id, isDefault, true, null));
        }

        return Page(
            Ref("showcase", component.Id),
            component.Name,
            component.Description,
            blocks,
            _allOptions ? [.. ShowcaseOptionPages.For(component).Select(page => OptionPage(component, page, fixture, storesVariant, mediaRefs))] : []);
    }

    /// <summary>One example per option, on the component's own demonstration block.</summary>
    private BlueprintPage OptionPage(
        IComponentDescriptor component,
        ShowcaseOptionPage page,
        JsonObject fixture,
        bool storesVariant,
        HashSet<string> mediaRefs)
    {
        JsonArray blocks = [IntroBlock(page.Summary)];
        foreach (ShowcaseExample example in page.Examples)
        {
            blocks.Add(new JsonObject
            {
                ["type"] = "text",
                ["heading"] = char.ToUpperInvariant(example.Heading[0]) + example.Heading[1..],
                ["body"] = "<p>" + example.Where + "</p>",
                ["settings"] = new JsonObject { ["variant"] = "default" },
            });

            JsonObject block = VariantBlock(fixture, storesVariant ? example.Variant ?? component.DefaultVariantId : null, mediaRefs, null, component.Id);
            JsonObject settings = block["settings"]!.AsObject();
            // A plain start: what the harvested block happened to have would hide or compete with the option.
            foreach (string own in new[] { "background", "sectionStyle", "spacing", SiteBuilderAliases.ComponentDesign })
            {
                settings.Remove(own);
            }

            if (example.Content?.ContainsKey("mediaSource") == true)
            {
                // The harvested Hero carries its photo in the kits' short form; Media Source replaces it.
                block.Remove("media");
                block.Remove("mediaAlt");
            }

            Merge(settings, example.Settings);
            Merge(block, example.Content);
            Rewrite(block, mediaRefs);
            blocks.Add(block);
        }

        return Page(Ref("showcase", component.Id) + "-" + page.Suffix, component.Name + ": " + page.Name, page.Summary, blocks, []);
    }

    private static void Merge(JsonObject target, JsonObject? values)
    {
        foreach (KeyValuePair<string, JsonNode?> value in values ?? [])
        {
            target[value.Key] = value.Value?.DeepClone();
        }
    }

    private static BlueprintPage Page(string pageRef, string name, string summary, JsonArray blocks, IReadOnlyList<BlueprintPage> children) =>
        new(pageRef,
            name,
            BlueprintPage.PageType,
            new JsonObject
            {
                [SiteBuilderAliases.MetaTitle] = name,
                [SiteBuilderAliases.MetaDescription] = Trim(summary, 160),
                // Hidden from both sitemaps and marked noindex, nofollow: a demonstration never competes with the
                // customer's own pages in search. noindex is not access control; the install offers protection too.
                [SiteBuilderAliases.NoIndex] = true,
            },
            blocks,
            children);

    // ---------------------------------------------------------------- blocks

    /// <summary>Lead copy with no heading of its own: the page's own title is already its H1.</summary>
    private static JsonObject IntroBlock(string description) =>
        new()
        {
            ["type"] = "text",
            ["body"] = "<p>" + description + "</p>",
            ["settings"] = new JsonObject { ["variant"] = "default" },
        };

    /// <summary>A heading that names what comes next, with the variant id so a customer can find it in Settings.</summary>
    private static JsonObject TextBlock(string heading, string description, string? variantId, string settingLabel = "Style") =>
        new()
        {
            ["type"] = "text",
            ["heading"] = heading,
            // The text component's copy lives in its rich-text body; "description" belongs to other components.
            ["body"] = "<p>" + (variantId is null
                ? description
                : $"{description} (Settings › {settingLabel}: <strong>{variantId}</strong>)") + "</p>",
            ["settings"] = new JsonObject { ["variant"] = "default" },
        };

    /// <summary>
    /// The site map component as a linked index of one showcase page's own children. The page has to be named: without
    /// a start page the block lists the website, which leaves out the showcase because it is hidden from search.
    /// </summary>
    private static JsonObject SiteMapBlock(string pageRef, string depth) =>
        new()
        {
            ["type"] = "siteMap",
            ["startPage"] = BlueprintTokens.Page + pageRef,
            ["depth"] = depth,
            ["settings"] = new JsonObject { ["variant"] = "tree" },
        };

    /// <summary>
    /// Pictures the showcase puts on a component's list items when the harvested fixture has none. The Card Grid
    /// is why this exists: four of its six styles (Image Top, Image Side, Horizontal, Featured) are about the
    /// picture, and the only shipped cards fixture carries text alone, so those styles demonstrated an empty
    /// frame. The refs are the packaged, theme-coloured covers the galleries already use — nothing downloaded,
    /// nothing hand-kept. A card that already has an image keeps it.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, (string Property, IReadOnlyList<string> Refs)> ItemImages =
        new Dictionary<string, (string, IReadOnlyList<string>)>(StringComparer.OrdinalIgnoreCase)
        {
            [StarterKitConstants.CardGridComponentId] = ("image", ["$media:cover-1", "$media:cover-2", "$media:cover-3"]),
        };

    /// <summary>
    /// A picture the showcase puts on a component itself when the harvested fixture has none. Three of the CTA
    /// Banner's five styles place its image (below the copy, beside it, behind it), and the shipped fixture carries
    /// none, so Centred, Split and Full Background all rendered the same brand band. A block with an image keeps it.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, (string Property, string Ref)> BlockImages =
        new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            [StarterKitConstants.CtaBannerComponentId] = ("media", "$media:hero"),
        };

    /// <summary>The harvested block, re-pointed at this variant, with links that would dangle sent to the index.</summary>
    private JsonObject VariantBlock(
        JsonObject fixture,
        string? variantId,
        HashSet<string> mediaRefs,
        (string Property, string Value)? settingOverride = null,
        string? componentId = null)
    {
        JsonObject block = fixture.DeepClone().AsObject();
        if (componentId is not null && ContentFlags.TryGetValue(componentId, out IReadOnlyDictionary<string, bool>? flags))
        {
            foreach (KeyValuePair<string, bool> flag in flags)
            {
                block[flag.Key] = flag.Value;
            }
        }

        if (block["settings"] is not JsonObject settings)
        {
            settings = [];
            block["settings"] = settings;
        }

        if (variantId is null)
        {
            settings.Remove("variant");
        }
        else
        {
            settings["variant"] = variantId;
        }

        if (settingOverride is { } so)
        {
            settings[so.Property] = so.Value;
        }

        if (componentId is not null && ItemImages.TryGetValue(componentId, out (string Property, IReadOnlyList<string> Refs) pictures) &&
            block["items"] is JsonArray items)
        {
            int next = 0;
            foreach (JsonNode? item in items)
            {
                if (item is not JsonObject entry || entry[pictures.Property] is not null)
                {
                    continue;
                }

                entry[pictures.Property] = pictures.Refs[next % pictures.Refs.Count];
                next++;
            }
        }

        if (componentId is not null && BlockImages.TryGetValue(componentId, out (string Property, string Ref) picture) &&
            block[picture.Property] is null)
        {
            block[picture.Property] = picture.Ref;
        }

        Rewrite(block, mediaRefs);
        return block;
    }

    /// <summary>
    /// A <c>$page:</c> reference to a page of the starter site the fixture was harvested from, which this plan does
    /// not create. A Page Listing whose source is such a page listed nothing and was hidden as empty; pointed at the
    /// showcase index, it lists the showcase's own sections.
    /// </summary>
    internal static bool DanglingPageRef(string text) =>
        text.StartsWith(BlueprintTokens.Page, StringComparison.Ordinal)
        && !text[BlueprintTokens.Page.Length..].StartsWith(IndexRef, StringComparison.Ordinal);

    /// <summary>
    /// Collects the media the block uses, and points every page link at the showcase index: a fixture harvested
    /// from a starter site links to that site's pages, which this plan does not create.
    /// </summary>
    private static void Rewrite(JsonNode? node, HashSet<string> mediaRefs)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["page"] is JsonValue) 
                {
                    obj["page"] = IndexRef;
                }

                foreach (KeyValuePair<string, JsonNode?> pair in obj.ToList())
                {
                    if (pair.Value is JsonValue value && value.TryGetValue(out string? text))
                    {
                        if (text.StartsWith(BlueprintTokens.Media, StringComparison.Ordinal))
                        {
                            mediaRefs.Add(text[BlueprintTokens.Media.Length..]);
                        }
                        else if (DanglingPageRef(text))
                        {
                            obj[pair.Key] = BlueprintTokens.Page + IndexRef;
                        }

                        continue;
                    }

                    Rewrite(pair.Value, mediaRefs);
                }

                break;
            case JsonArray array:
                for (int i = 0; i < array.Count; i++)
                {
                    if (array[i] is JsonValue value && value.TryGetValue(out string? text) && DanglingPageRef(text))
                    {
                        array[i] = BlueprintTokens.Page + IndexRef;
                        continue;
                    }

                    Rewrite(array[i], mediaRefs);
                }

                break;
        }
    }

    // ---------------------------------------------------------------- fixtures

    /// <summary>
    /// The richest block of each type across the shipped starter sites. Richest, not first: a block with more
    /// fields demonstrates more of the component, and every one of them is already valid for the converter.
    /// </summary>
    private Dictionary<string, (string Type, JsonObject Block)> HarvestFixtures()
    {
        Dictionary<string, (string Type, JsonObject Block)> best = new(StringComparer.OrdinalIgnoreCase);
        Collect(Supplementary(), best);
        foreach (StarterSiteBlueprint kit in _catalog.All)
        {
            foreach (BlueprintPage page in kit.AllPages())
            {
                Collect(page.Blocks, best);
            }
        }

        return best;
    }

    private static void Collect(JsonNode? node, Dictionary<string, (string Type, JsonObject Block)> best)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["type"] is JsonValue typeValue && typeValue.TryGetValue(out string? type) &&
                    BlueprintValueConverter.BlockTypes.ContainsKey(type))
                {
                    if (!best.TryGetValue(type, out (string Type, JsonObject Block) current) || Weight(obj) > Weight(current.Block))
                    {
                        best[type] = (type, obj.DeepClone().AsObject());
                    }
                }

                foreach (KeyValuePair<string, JsonNode?> pair in obj)
                {
                    Collect(pair.Value, best);
                }

                break;
            case JsonArray array:
                foreach (JsonNode? item in array)
                {
                    Collect(item, best);
                }

                break;
        }
    }

    /// <summary>
    /// Demonstration blocks for the few components no starter site happens to ship. Embedded in the package and
    /// written in the same shorthand, so the same converter validates them; a kit's own block always wins, because
    /// it is content someone wrote for a real page.
    /// </summary>
    private static JsonNode? Supplementary()
    {
        using Stream? stream = typeof(ShowcaseBlueprintBuilder).Assembly
            .GetManifestResourceStream("UMBFY.Umbraco.StarterKit.StarterSites.Showcase.fixtures.json");
        if (stream is null)
        {
            return null;
        }

        using StreamReader reader = new(stream);
        return JsonNode.Parse(reader.ReadToEnd());
    }

    /// <summary>How much of a component a block demonstrates: its own fields, plus the items it carries.</summary>
    private static int Weight(JsonObject block) =>
        block.Count + block.Sum(p => p.Value is JsonArray array ? array.Count * 2 : 0);

    /// <summary>The media declarations for the refs the chosen fixtures use, taken from the kits that declare them.</summary>
    private IReadOnlyList<BlueprintMedia> Media(IReadOnlyCollection<string> refs)
    {
        Dictionary<string, BlueprintMedia> byRef = new(StringComparer.Ordinal);
        foreach (StarterSiteBlueprint kit in _catalog.All)
        {
            foreach (BlueprintMedia item in kit.Media)
            {
                if (refs.Contains(item.Ref))
                {
                    byRef.TryAdd(item.Ref, item);
                }
            }
        }

        if (refs.Contains(ShowcaseOptionPages.Clip.Ref))
        {
            byRef[ShowcaseOptionPages.Clip.Ref] = ShowcaseOptionPages.Clip;
        }

        return byRef.Values.OrderBy(m => m.Ref, StringComparer.Ordinal).ToArray();
    }

    // ---------------------------------------------------------------- helpers

    private static string? BlockTypeOf(IComponentDescriptor component) =>
        BlueprintValueConverter.BlockTypes
            .FirstOrDefault(p => string.Equals(p.Value, component.ContentElementAlias, StringComparison.OrdinalIgnoreCase))
            .Key;

    private static string GapFor(IComponentDescriptor component, string? blockType)
    {
        if (ChromeCategories.Contains(component.Category))
        {
            return ShowcaseGaps.Chrome;
        }

        return blockType is null ? ShowcaseGaps.NotABlock : ShowcaseGaps.NoFixture;
    }

    private static int Rank(string category)
    {
        int index = Array.FindIndex(CategoryOrder, c => string.Equals(c, category, StringComparison.OrdinalIgnoreCase));
        return index < 0 ? CategoryOrder.Length : index;
    }

    /// <summary>A stable, readable page ref: <c>showcase-hero</c> from <c>umbfy.component.hero</c>.</summary>
    private static string Ref(string prefix, string id)
    {
        string tail = id.StartsWith("umbfy.component.", StringComparison.OrdinalIgnoreCase)
            ? id["umbfy.component.".Length..]
            : id;
        return prefix + "-" + tail.Replace('.', '-').Replace(' ', '-').ToLowerInvariant();
    }

    private static string Title(string value) =>
        value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];

    private static string Trim(string value, int max) =>
        value.Length <= max ? value : value[..(max - 1)].TrimEnd() + "…";
}
