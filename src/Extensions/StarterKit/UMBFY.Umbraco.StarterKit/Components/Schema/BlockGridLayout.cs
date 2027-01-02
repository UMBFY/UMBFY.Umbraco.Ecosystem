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
        string EditorSize = "medium",
        string Thumbnail = "");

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
            EditorSize: "large", Thumbnail: "section"),
        new(SiteBuilderAliases.TwoColumnsBlockKey, SiteBuilderAliases.TwoColumnsSettingsKey, "Two Columns {=internalName}", SiteBuilderAliases.GroupLayoutKey,
            Areas:
            [
                new(SiteBuilderAliases.TwoColumnsLeftAreaKey, SiteBuilderAliases.AreaLeft, 6, "Add to left column", ContentOnly: true),
                new(SiteBuilderAliases.TwoColumnsRightAreaKey, SiteBuilderAliases.AreaRight, 6, "Add to right column", ContentOnly: true),
            ],
            EditorSize: "large", Thumbnail: "two-columns"),
        new(SiteBuilderAliases.ThreeColumnsBlockKey, SiteBuilderAliases.ThreeColumnsSettingsKey, "Three Columns {=internalName}", SiteBuilderAliases.GroupLayoutKey,
            Areas:
            [
                new(SiteBuilderAliases.ThreeColumnsFirstAreaKey, SiteBuilderAliases.AreaFirst, 4, "Add", ContentOnly: true),
                new(SiteBuilderAliases.ThreeColumnsSecondAreaKey, SiteBuilderAliases.AreaSecond, 4, "Add", ContentOnly: true),
                new(SiteBuilderAliases.ThreeColumnsThirdAreaKey, SiteBuilderAliases.AreaThird, 4, "Add", ContentOnly: true),
            ],
            EditorSize: "large", Thumbnail: "three-columns"),
        new(SiteBuilderAliases.SpacerBlockKey, null, "Spacer ({=size})", SiteBuilderAliases.GroupLayoutKey, EditorSize: "small", Thumbnail: "spacer"),

        // Heroes — Heading Editor is Plain.Json; use UFM so labels show text, not [object Object]
        new(ComponentSchemaAliases.HeroContentKey, ComponentSchemaAliases.HeroSettingsKey, WithHeading("Hero"), SiteBuilderAliases.GroupHeroKey, AllowInAreas: false, Thumbnail: "hero"),
        new(ComponentSchemaAliases.HeroSliderContentKey, ComponentSchemaAliases.HeroSliderSettingsKey, "Hero Slider {=sliderLabel}", SiteBuilderAliases.GroupHeroKey, AllowInAreas: false, EditorSize: "large", Thumbnail: "hero-slider"),

        // Content
        new(ComponentSchemaAliases.TextSectionContentKey, ComponentSchemaAliases.TextSectionSettingsKey, WithHeading("Text"), SiteBuilderAliases.GroupContentKey, Thumbnail: "text"),
        new(ComponentSchemaAliases.CodeContentKey, ComponentSchemaAliases.CodeSettingsKey, WithHeading("Code Block"), SiteBuilderAliases.GroupContentKey, Thumbnail: "code"),
        new(ComponentSchemaAliases.ContentMediaContentKey, ComponentSchemaAliases.ContentMediaSettingsKey, WithHeading("Text + Image"), SiteBuilderAliases.GroupContentKey, Thumbnail: "text-image"),
        new(SiteBuilderAliases.ImageBlockKey, SiteBuilderAliases.ImageBlockSettingsKey, "Image {=caption}", SiteBuilderAliases.GroupContentKey, Thumbnail: "image"),
        new(ComponentSchemaAliases.FaqContentKey, ComponentSchemaAliases.FaqSettingsKey, WithHeading("FAQ"), SiteBuilderAliases.GroupContentKey, Thumbnail: "faq"),
        new(ComponentSchemaAliases.TabsContentKey, ComponentSchemaAliases.TabsSettingsKey, WithHeading("Tabs"), SiteBuilderAliases.GroupContentKey, Thumbnail: "tabs"),
        new(ComponentSchemaAliases.ScheduleContentKey, ComponentSchemaAliases.ScheduleSettingsKey, WithHeading("Schedule"), SiteBuilderAliases.GroupContentKey, Thumbnail: "schedule"),

        // Features & lists
        new(ComponentSchemaAliases.FeatureGridContentKey, ComponentSchemaAliases.FeatureGridSettingsKey, WithHeading("Features"), SiteBuilderAliases.GroupFeaturesKey, Thumbnail: "features"),
        new(ComponentSchemaAliases.IconListContentKey, ComponentSchemaAliases.IconListSettingsKey, WithHeading("Icon List"), SiteBuilderAliases.GroupFeaturesKey, Thumbnail: "icon-list"),
        new(ComponentSchemaAliases.ProcessContentKey, ComponentSchemaAliases.ProcessSettingsKey, WithHeading("Process"), SiteBuilderAliases.GroupFeaturesKey, Thumbnail: "process"),
        new(ComponentSchemaAliases.CardGridContentKey, ComponentSchemaAliases.CardGridSettingsKey, WithHeading("Cards"), SiteBuilderAliases.GroupFeaturesKey, Thumbnail: "cards"),
        new(ComponentSchemaAliases.CaseStudyContentKey, ComponentSchemaAliases.CaseStudySettingsKey, WithHeading("Case Studies"), SiteBuilderAliases.GroupFeaturesKey, Thumbnail: "case-studies"),
        new(ComponentSchemaAliases.RelatedContentKey, ComponentSchemaAliases.RelatedContentSettingsKey, WithHeading("Page Listing"), SiteBuilderAliases.GroupFeaturesKey, Thumbnail: "page-listing"),
        new(ComponentSchemaAliases.SiteMapContentKey, ComponentSchemaAliases.SiteMapSettingsKey, WithHeading("Site Map"), SiteBuilderAliases.GroupFeaturesKey, Thumbnail: "site-map"),
        new(SiteBuilderAliases.SearchResultsBlockKey, SiteBuilderAliases.SearchResultsSettingsKey, "Search Results", SiteBuilderAliases.GroupContentKey, Thumbnail: "search-results"),

        // Social proof
        new(ComponentSchemaAliases.TestimonialsContentKey, ComponentSchemaAliases.TestimonialsSettingsKey, WithHeading("Testimonials"), SiteBuilderAliases.GroupSocialProofKey, Thumbnail: "testimonials"),
        new(ComponentSchemaAliases.StatisticsContentKey, ComponentSchemaAliases.StatisticsSettingsKey, WithHeading("Statistics"), SiteBuilderAliases.GroupSocialProofKey, Thumbnail: "statistics"),
        new(ComponentSchemaAliases.LogoCloudContentKey, ComponentSchemaAliases.LogoCloudSettingsKey, WithHeading("Logos"), SiteBuilderAliases.GroupSocialProofKey, Thumbnail: "logos"),
        new(ComponentSchemaAliases.TeamContentKey, ComponentSchemaAliases.TeamSettingsKey, WithHeading("Team"), SiteBuilderAliases.GroupSocialProofKey, Thumbnail: "team"),

        // Conversion
        new(ComponentSchemaAliases.CtaBannerContentKey, ComponentSchemaAliases.CtaBannerSettingsKey, WithHeading("Call to Action"), SiteBuilderAliases.GroupConversionKey, Thumbnail: "call-to-action"),
        new(ComponentSchemaAliases.PricingContentKey, ComponentSchemaAliases.PricingSettingsKey, WithHeading("Pricing"), SiteBuilderAliases.GroupConversionKey, Thumbnail: "pricing"),
        new(ComponentSchemaAliases.CountdownContentKey, ComponentSchemaAliases.CountdownSettingsKey, WithHeading("Countdown"), SiteBuilderAliases.GroupConversionKey, Thumbnail: "countdown"),
        new(SiteBuilderAliases.ContactFormBlockKey, SiteBuilderAliases.ContactFormSettingsKey, WithHeading("Contact Form"), SiteBuilderAliases.GroupConversionKey, Thumbnail: "contact-form"),
        new(SiteBuilderAliases.NewsletterBlockKey, SiteBuilderAliases.NewsletterSettingsKey, WithHeading("Newsletter"), SiteBuilderAliases.GroupConversionKey, Thumbnail: "newsletter"),

        // Media
        new(ComponentSchemaAliases.ImageGalleryContentKey, ComponentSchemaAliases.ImageGallerySettingsKey, WithHeading("Gallery"), SiteBuilderAliases.GroupMediaKey, Thumbnail: "gallery"),
        new(ComponentSchemaAliases.InstagramFeedContentKey, ComponentSchemaAliases.InstagramFeedSettingsKey, WithHeading("Instagram Feed"), SiteBuilderAliases.GroupMediaKey, Thumbnail: "instagram"),
        new(ComponentSchemaAliases.VideoEmbedContentKey, ComponentSchemaAliases.VideoEmbedSettingsKey, WithHeading("Video"), SiteBuilderAliases.GroupMediaKey, Thumbnail: "video"),
        new(ComponentSchemaAliases.MapContentKey, ComponentSchemaAliases.MapSettingsKey, WithHeading("Map & Location"), SiteBuilderAliases.GroupMediaKey, Thumbnail: "map"),
        new(ComponentSchemaAliases.EmbedContentKey, ComponentSchemaAliases.EmbedSettingsKey, WithHeading("Safe Embed"), SiteBuilderAliases.GroupMediaKey, Thumbnail: "safe-embed"),
        new(ComponentSchemaAliases.HtmlEmbedContentKey, ComponentSchemaAliases.HtmlEmbedSettingsKey, WithHeading("HTML Embed"), SiteBuilderAliases.GroupMediaKey, Thumbnail: "html-embed"),
    ];

    private static readonly BlockDefinition InqivoBlock = new(
        ComponentSchemaAliases.InqivoFormContentKey, ComponentSchemaAliases.InqivoFormSettingsKey,
        WithHeading("Inqivo Form"), SiteBuilderAliases.GroupConversionKey, Thumbnail: "contact-form");

    private static string WithHeading(string prefix) =>
        prefix + ": " + global::UMBFY.Umbraco.StarterKit.Components.HeadingValue.LabelExpression;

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
    public static IDictionary<string, object> BuildConfiguration(IDictionary<string, object>? existing) =>
        BuildConfiguration(existing, includeInqivo: false);

    internal static IDictionary<string, object> BuildConfiguration(IDictionary<string, object>? existing, bool includeInqivo) =>
        BlockGridConfigurationBuilder.Build(
            (includeInqivo ? Blocks.Append(InqivoBlock) : Blocks)
                .Select(block => ToGridBlock(block, includeInqivo)).ToArray(),
            Groups,
            existing,
            "Add section or block");

    /// <summary>True when the stored configuration already matches (avoids rewriting on every boot).</summary>
    public static bool IsEquivalent(IDictionary<string, object>? existing, IDictionary<string, object> target) =>
        BlockGridConfigurationBuilder.IsEquivalent(existing, target);

    private static GridBlock ToGridBlock(BlockDefinition block, bool includeInqivo) => new(
        block.ContentKey,
        block.SettingsKey,
        block.Label,
        block.GroupKey,
        AllowAtRoot: true,
        block.AllowInAreas,
        (block.Areas ?? []).Select(a => new GridArea(a.Key, a.Alias, a.ColumnSpan, a.CreateLabel, a.ContentOnly ? (includeInqivo ? ColumnContentKeys.Append(InqivoBlock.ContentKey).ToArray() : ColumnContentKeys) : [])).ToArray(),
        block.EditorSize,
        BlockThumbnails.Url(block.Thumbnail));

    /// <summary>The thumbnail file of every package block (file name without extension), for tests.</summary>
    public static IReadOnlyCollection<string> ThumbnailFiles { get; } = Blocks.Select(b => b.Thumbnail).ToArray();
}
