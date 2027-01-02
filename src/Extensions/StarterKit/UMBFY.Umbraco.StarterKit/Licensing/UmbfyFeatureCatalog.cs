using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.Licensing;

/// <summary>A feature a plan can include: a block, a module, a look (theme) or a starter kit.</summary>
/// <param name="Key">Stable key stored in licences (never rename: issued licences carry it).</param>
/// <param name="Name">Name shown in the plan editor and the licence screen.</param>
/// <param name="Group">Basics, Blocks, Modules, Looks or Starter kits.</param>
/// <param name="Description">What the feature gives a site.</param>
/// <param name="Core">Always included, in every plan and without a licence, so a site can never lose its basic layout.</param>
/// <param name="ElementAliases">Block element types this feature unlocks (empty for modules, looks and kits).</param>
public sealed record UmbfyFeature(
    string Key,
    string Name,
    string Group,
    string Description,
    bool Core,
    IReadOnlyList<string> ElementAliases);

/// <summary>
/// 0.99: every licensable feature of the Starter Kit. Plans are sets of these keys; licences carry the keys of the
/// plan they were issued from. Core features are always on so a site keeps its layout, text and contact form.
/// </summary>
public static class UmbfyFeatureCatalog
{
    public const string GroupBasics = "Basics";
    public const string GroupBlocks = "Blocks";
    public const string GroupModules = "Modules";
    public const string GroupLooks = "Looks";
    public const string GroupKits = "Starter kits";

    public const string LayoutKey = "umbfy.core.layout";
    public const string FormsKey = "umbfy.core.forms";
    public const string NewsletterKey = "umbfy.component.newsletter";
    public const string BlogKey = "umbfy.module.blog";
    public const string BottomDockKey = "umbfy.module.bottom-dock";
    public const string KitPrefix = "umbfy.kit.";

    /// <summary>The key of a starter kit.</summary>
    public static string KitKey(string kitId) => KitPrefix + kitId;

    public static IReadOnlyList<UmbfyFeature> All { get; } =
    [
        // Basics: always included.
        Basic(LayoutKey, "Sections, columns, images and spacers", "Page structure: sections, two and three columns, images and spacers.",
            SiteBuilderAliases.SectionBlock, SiteBuilderAliases.TwoColumnsBlock, SiteBuilderAliases.ThreeColumnsBlock,
            SiteBuilderAliases.ImageBlock, SiteBuilderAliases.SpacerBlock),
        Basic(StarterKitConstants.TextSectionComponentId, "Text", "Headings and rich text.", ComponentSchemaAliases.TextSectionContent),
        Basic(StarterKitConstants.HeroComponentId, "Hero", "The page banner.", ComponentSchemaAliases.HeroContent),
        Basic(FormsKey, "Contact form and search results", "The contact form and the search results block.",
            SiteBuilderAliases.ContactFormBlock, SiteBuilderAliases.SearchResultsBlock, ComponentSchemaAliases.InqivoFormContent),
        Basic(StarterKitConstants.SiteMapComponentId, "Site Map", "A list of every page for visitors (an HTML sitemap).", ComponentSchemaAliases.SiteMapContent),
        new(StarterKitConstants.DefaultThemeId, "Neutral look", GroupBasics, "The neutral starting look.", true, []),
        new(KitKey("blank"), "Blank website", GroupBasics, "The blank starter site.", true, []),

        // Blocks: sold per plan.
        Block(StarterKitConstants.HeroSliderComponentId, "Hero Slider", ComponentSchemaAliases.HeroSliderContent),
        Block(StarterKitConstants.FeatureGridComponentId, "Feature Grid", ComponentSchemaAliases.FeatureGridContent),
        Block(StarterKitConstants.CardGridComponentId, "Card Grid", ComponentSchemaAliases.CardGridContent),
        Block(StarterKitConstants.ContentMediaComponentId, "Content + Media", ComponentSchemaAliases.ContentMediaContent),
        Block(StarterKitConstants.CtaBannerComponentId, "Call to Action", ComponentSchemaAliases.CtaBannerContent),
        Block(StarterKitConstants.FaqAccordionComponentId, "Accordion (FAQ)", ComponentSchemaAliases.FaqContent),
        Block(StarterKitConstants.TabsComponentId, "Tabs", ComponentSchemaAliases.TabsContent),
        Block(StarterKitConstants.TestimonialsComponentId, "Testimonials", ComponentSchemaAliases.TestimonialsContent),
        Block(StarterKitConstants.StatisticsComponentId, "Statistics", ComponentSchemaAliases.StatisticsContent),
        Block(StarterKitConstants.LogoCloudComponentId, "Logo Cloud", ComponentSchemaAliases.LogoCloudContent),
        Block(StarterKitConstants.PricingTableComponentId, "Pricing", ComponentSchemaAliases.PricingContent),
        Block(StarterKitConstants.IconListComponentId, "Icon List", ComponentSchemaAliases.IconListContent),
        Block(StarterKitConstants.ImageGalleryComponentId, "Image Gallery", ComponentSchemaAliases.ImageGalleryContent),
        Block(StarterKitConstants.VideoEmbedComponentId, "Video", ComponentSchemaAliases.VideoEmbedContent),
        Block(StarterKitConstants.RelatedContentComponentId, "Page Listing", ComponentSchemaAliases.RelatedContent),
        Block(StarterKitConstants.TeamComponentId, "Team", ComponentSchemaAliases.TeamContent),
        Block(StarterKitConstants.ProcessComponentId, "Process", ComponentSchemaAliases.ProcessContent),
        Block(StarterKitConstants.CaseStudyComponentId, "Case Studies", ComponentSchemaAliases.CaseStudyContent),
        Block(StarterKitConstants.CountdownComponentId, "Countdown", ComponentSchemaAliases.CountdownContent),
        Block(StarterKitConstants.ScheduleComponentId, "Schedule", ComponentSchemaAliases.ScheduleContent),
        Block(StarterKitConstants.MapComponentId, "Map & Location", ComponentSchemaAliases.MapContent),
        Block(StarterKitConstants.EmbedComponentId, "Safe Embed", ComponentSchemaAliases.EmbedContent),
        Block(StarterKitConstants.HtmlEmbedComponentId, "HTML Embed", ComponentSchemaAliases.HtmlEmbedContent),
        Block(StarterKitConstants.CodeComponentId, "Code Block", ComponentSchemaAliases.CodeContent),
        Block(StarterKitConstants.InstagramFeedComponentId, "Instagram Feed", ComponentSchemaAliases.InstagramFeedContent),
        Block(NewsletterKey, "Newsletter Signup", SiteBuilderAliases.NewsletterBlock),

        // Modules.
        new(BlogKey, "Blog & articles", GroupModules,
            "Article pages (dated posts with author and summary). Without it, article pages are not shown to visitors, are left out of the sitemap and listings, and editors cannot create new ones.",
            false, []),
        new(BottomDockKey, "Phone bottom bar", GroupModules,
            "The bottom navigation bar on phones and tablets (Header Design › Bottom dock).", false, []),

        // Looks.
        Look(BrandThemeIds.Studio, "Studio look"),
        Look(BrandThemeIds.Launch, "Launch look"),
        Look(BrandThemeIds.Harbor, "Harbor look"),
        Look(BrandThemeIds.Advisor, "Advisor look"),

        // Starter kits.
        Kit("agency", "Agency & Studio kit"),
        Kit("saas", "SaaS & Product kit"),
        Kit("local-business", "Local Business kit"),
        Kit("consultant", "Consultant kit"),
    ];

    private static readonly Dictionary<string, UmbfyFeature> ByKey = All.ToDictionary(f => f.Key, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, UmbfyFeature> ByElement = All
        .SelectMany(f => f.ElementAliases.Select(a => (Alias: a, Feature: f)))
        .ToDictionary(x => x.Alias, x => x.Feature, StringComparer.Ordinal);

    /// <summary>Keys of the always-included features.</summary>
    public static IReadOnlySet<string> CoreKeys { get; } = All.Where(f => f.Core).Select(f => f.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static UmbfyFeature? Find(string key) => ByKey.GetValueOrDefault(key);

    /// <summary>The feature a block element type belongs to; null for blocks that are never licensed (header and footer items).</summary>
    public static UmbfyFeature? ForElement(string elementAlias) => ByElement.GetValueOrDefault(elementAlias);

    /// <summary>Only known keys, without duplicates, in catalogue order (unknown keys in a plan are dropped).</summary>
    public static IReadOnlyList<string> Normalize(IEnumerable<string>? keys)
    {
        HashSet<string> wanted = new(keys ?? [], StringComparer.OrdinalIgnoreCase);
        return All.Where(f => wanted.Contains(f.Key)).Select(f => f.Key).ToArray();
    }

    private static UmbfyFeature Basic(string key, string name, string description, params string[] aliases) =>
        new(key, name, GroupBasics, description, true, aliases);

    private static UmbfyFeature Block(string key, string name, string alias) =>
        new(key, name, GroupBlocks, "The " + name + " block.", false, [alias]);

    private static UmbfyFeature Look(string themeId, string name) =>
        new(themeId, name, GroupLooks, "Start new sites from the " + name.Replace(" look", string.Empty, StringComparison.Ordinal) + " theme.", false, []);

    private static UmbfyFeature Kit(string kitId, string name) =>
        new(KitKey(kitId), name, GroupKits, "Create sites from the " + name.Replace(" kit", string.Empty, StringComparison.Ordinal) + " starter site.", false, []);
}
