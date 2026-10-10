using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.SiteBuilder;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Editor-facing configuration of the package Block Grid ("UMBFY Starter Kit Block Grid"):
/// grouped "Add block" catalogue, readable block labels, layout blocks with areas, and blocks
/// fixed to full width so what editors see in the backoffice matches the rendered site.
/// Blocks a site has added itself are preserved.
/// </summary>
public static class BlockGridLayout
{
    private sealed record BlockDefinition(
        Guid ContentKey,
        Guid? SettingsKey,
        string Label,
        Guid GroupKey,
        bool AllowInAreas = true,
        IReadOnlyList<AreaDefinition>? Areas = null,
        string EditorSize = "medium");

    private sealed record AreaDefinition(Guid Key, string Alias, int ColumnSpan, string CreateLabel, bool ContentOnly);

    private static readonly IReadOnlyList<(Guid Key, string Name)> Groups =
    [
        (SiteBuilderAliases.GroupLayoutKey, "Layout"),
        (SiteBuilderAliases.GroupHeroKey, "Heroes"),
        (SiteBuilderAliases.GroupContentKey, "Content"),
        (SiteBuilderAliases.GroupFeaturesKey, "Features & Lists"),
        (SiteBuilderAliases.GroupSocialProofKey, "Social Proof"),
        (SiteBuilderAliases.GroupConversionKey, "Conversion"),
        (SiteBuilderAliases.GroupMediaKey, "Media"),
    ];

    private static readonly IReadOnlyList<BlockDefinition> Blocks =
    [
        // Layout
        new(SiteBuilderAliases.SectionBlockKey, SiteBuilderAliases.SectionBlockSettingsKey, "Section {=internalName}", SiteBuilderAliases.GroupLayoutKey,
            AllowInAreas: false,
            Areas: [new(SiteBuilderAliases.SectionAreaKey, SiteBuilderAliases.AreaContent, 12, "Add to section", ContentOnly: false)],
            EditorSize: "large"),
        new(SiteBuilderAliases.TwoColumnsBlockKey, SiteBuilderAliases.TwoColumnsSettingsKey, "Two Columns {=internalName}", SiteBuilderAliases.GroupLayoutKey,
            Areas:
            [
                new(SiteBuilderAliases.TwoColumnsLeftAreaKey, SiteBuilderAliases.AreaLeft, 6, "Add to left column", ContentOnly: true),
                new(SiteBuilderAliases.TwoColumnsRightAreaKey, SiteBuilderAliases.AreaRight, 6, "Add to right column", ContentOnly: true),
            ],
            EditorSize: "large"),
        new(SiteBuilderAliases.ThreeColumnsBlockKey, SiteBuilderAliases.ThreeColumnsSettingsKey, "Three Columns {=internalName}", SiteBuilderAliases.GroupLayoutKey,
            Areas:
            [
                new(SiteBuilderAliases.ThreeColumnsFirstAreaKey, SiteBuilderAliases.AreaFirst, 4, "Add", ContentOnly: true),
                new(SiteBuilderAliases.ThreeColumnsSecondAreaKey, SiteBuilderAliases.AreaSecond, 4, "Add", ContentOnly: true),
                new(SiteBuilderAliases.ThreeColumnsThirdAreaKey, SiteBuilderAliases.AreaThird, 4, "Add", ContentOnly: true),
            ],
            EditorSize: "large"),
        new(SiteBuilderAliases.SpacerBlockKey, null, "Spacer ({=size})", SiteBuilderAliases.GroupLayoutKey, EditorSize: "small"),

        // Heroes
        new(ComponentSchemaAliases.HeroContentKey, ComponentSchemaAliases.HeroSettingsKey, "Hero: {=heading}", SiteBuilderAliases.GroupHeroKey, AllowInAreas: false),

        // Content
        new(ComponentSchemaAliases.TextSectionContentKey, ComponentSchemaAliases.TextSectionSettingsKey, "Text: {=heading}", SiteBuilderAliases.GroupContentKey),
        new(ComponentSchemaAliases.ContentMediaContentKey, ComponentSchemaAliases.ContentMediaSettingsKey, "Text + Image: {=heading}", SiteBuilderAliases.GroupContentKey),
        new(SiteBuilderAliases.ImageBlockKey, SiteBuilderAliases.ImageBlockSettingsKey, "Image {=caption}", SiteBuilderAliases.GroupContentKey),
        new(ComponentSchemaAliases.FaqContentKey, ComponentSchemaAliases.FaqSettingsKey, "FAQ: {=heading}", SiteBuilderAliases.GroupContentKey),
        new(ComponentSchemaAliases.TabsContentKey, ComponentSchemaAliases.TabsSettingsKey, "Tabs: {=heading}", SiteBuilderAliases.GroupContentKey),

        // Features & lists
        new(ComponentSchemaAliases.FeatureGridContentKey, ComponentSchemaAliases.FeatureGridSettingsKey, "Features: {=heading}", SiteBuilderAliases.GroupFeaturesKey),
        new(ComponentSchemaAliases.IconListContentKey, ComponentSchemaAliases.IconListSettingsKey, "Icon List: {=heading}", SiteBuilderAliases.GroupFeaturesKey),
        new(ComponentSchemaAliases.CardGridContentKey, ComponentSchemaAliases.CardGridSettingsKey, "Cards: {=heading}", SiteBuilderAliases.GroupFeaturesKey),
        new(ComponentSchemaAliases.RelatedContentKey, ComponentSchemaAliases.RelatedContentSettingsKey, "Page Listing: {=heading}", SiteBuilderAliases.GroupFeaturesKey),

        // Social proof
        new(ComponentSchemaAliases.TestimonialsContentKey, ComponentSchemaAliases.TestimonialsSettingsKey, "Testimonials: {=heading}", SiteBuilderAliases.GroupSocialProofKey),
        new(ComponentSchemaAliases.StatisticsContentKey, ComponentSchemaAliases.StatisticsSettingsKey, "Statistics: {=heading}", SiteBuilderAliases.GroupSocialProofKey),
        new(ComponentSchemaAliases.LogoCloudContentKey, ComponentSchemaAliases.LogoCloudSettingsKey, "Logos: {=heading}", SiteBuilderAliases.GroupSocialProofKey),

        // Conversion
        new(ComponentSchemaAliases.CtaBannerContentKey, ComponentSchemaAliases.CtaBannerSettingsKey, "Call to Action: {=heading}", SiteBuilderAliases.GroupConversionKey),
        new(ComponentSchemaAliases.PricingContentKey, ComponentSchemaAliases.PricingSettingsKey, "Pricing: {=heading}", SiteBuilderAliases.GroupConversionKey),
        new(SiteBuilderAliases.ContactFormBlockKey, SiteBuilderAliases.ContactFormSettingsKey, "Contact Form: {=heading}", SiteBuilderAliases.GroupConversionKey),
        new(SiteBuilderAliases.NewsletterBlockKey, SiteBuilderAliases.NewsletterSettingsKey, "Newsletter: {=heading}", SiteBuilderAliases.GroupConversionKey),

        // Media
        new(ComponentSchemaAliases.ImageGalleryContentKey, ComponentSchemaAliases.ImageGallerySettingsKey, "Gallery: {=heading}", SiteBuilderAliases.GroupMediaKey),
        new(ComponentSchemaAliases.VideoEmbedContentKey, ComponentSchemaAliases.VideoEmbedSettingsKey, "Video: {=heading}", SiteBuilderAliases.GroupMediaKey),
    ];

    /// <summary>Content element keys owned by the package grid.</summary>
    public static IReadOnlyCollection<Guid> PackageBlockKeys { get; } = Blocks.Select(b => b.ContentKey).ToArray();

    /// <summary>Blocks allowed inside column areas (everything except layout blocks and heroes).</summary>
    public static IReadOnlyCollection<Guid> ColumnContentKeys { get; } = Blocks
        .Where(b => b.GroupKey != SiteBuilderAliases.GroupLayoutKey && b.AllowInAreas)
        .Select(b => b.ContentKey)
        .ToArray();

    /// <summary>
    /// Builds the full configuration, keeping blocks the site added that are not package-owned.
    /// </summary>
    public static IDictionary<string, object> BuildConfiguration(IDictionary<string, object>? existing)
    {
        JsonArray blocks = [];
        foreach (BlockDefinition block in Blocks)
        {
            blocks.Add(BuildBlock(block));
        }

        foreach (JsonObject custom in ExistingBlocks(existing).Where(b => !IsPackageBlock(b)))
        {
            blocks.Add(custom.DeepClone());
        }

        JsonArray groups = [];
        foreach ((Guid key, string name) in Groups)
        {
            groups.Add(new JsonObject { ["key"] = key.ToString(), ["name"] = name });
        }

        foreach (JsonObject customGroup in ExistingArray(existing, "blockGroups").OfType<JsonObject>()
                     .Where(g => Groups.All(p => !string.Equals(p.Key.ToString(), g["key"]?.GetValue<string>(), StringComparison.OrdinalIgnoreCase))))
        {
            groups.Add(customGroup.DeepClone());
        }

        return new Dictionary<string, object>
        {
            ["blocks"] = blocks,
            ["blockGroups"] = groups,
            ["gridColumns"] = 12,
            ["validationLimit"] = new JsonObject(),
            ["createLabel"] = "Add section or block",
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

    private static JsonObject BuildBlock(BlockDefinition block)
    {
        JsonObject node = new()
        {
            ["contentElementTypeKey"] = block.ContentKey.ToString(),
            ["label"] = block.Label,
            ["groupKey"] = block.GroupKey.ToString(),
            ["allowAtRoot"] = true,
            ["allowInAreas"] = block.AllowInAreas,
            ["columnSpanOptions"] = new JsonArray(new JsonObject { ["columnSpan"] = 12 }),
            ["rowMinSpan"] = 1,
            ["rowMaxSpan"] = 1,
            ["editorSize"] = block.EditorSize,
            ["forceHideContentEditorInOverlay"] = false,
        };

        if (block.SettingsKey is Guid settings)
        {
            node["settingsElementTypeKey"] = settings.ToString();
        }

        JsonArray areas = [];
        foreach (AreaDefinition area in block.Areas ?? [])
        {
            JsonArray allowance = [];
            if (area.ContentOnly)
            {
                foreach (Guid key in ColumnContentKeys)
                {
                    allowance.Add(new JsonObject { ["elementTypeKey"] = key.ToString() });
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

    private static bool IsPackageBlock(JsonObject block)
    {
        string? key = block["contentElementTypeKey"]?.GetValue<string>();
        return Guid.TryParse(key, out Guid parsed) && PackageBlockKeys.Contains(parsed);
    }

    private static IEnumerable<JsonObject> ExistingBlocks(IDictionary<string, object>? existing) =>
        ExistingArray(existing, "blocks").OfType<JsonObject>();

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
