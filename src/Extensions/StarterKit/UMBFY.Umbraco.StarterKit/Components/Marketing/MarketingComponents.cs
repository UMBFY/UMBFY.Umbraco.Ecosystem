using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

file static class Mc
{
    public static ComponentAppearanceSettings Defaults => ComponentAppearanceSettings.TextSectionDefaults with
    {
        PaddingTokenId = "space.8",
    };

    public static ComponentCapability Standard =>
        ComponentCapability.SupportsVariants | ComponentCapability.SupportsAppearanceTokens |
        ComponentCapability.SupportsResponsive | ComponentCapability.Previewable;

    public static ComponentCapability WithButtons =>
        Standard | ComponentCapability.SupportsButtonGroup | ComponentCapability.SupportsTracking;
}

public sealed class FeatureGridComponent : IComponentDescriptor
{
    public static FeatureGridComponent Instance { get; } = new();
    public string Id => StarterKitConstants.FeatureGridComponentId;
    public string Name => "Feature Grid";
    public string Category => ComponentCategory.FeaturesAndBenefits.Id;
    public string Description => "Reorderable feature items with icons and optional CTA.";
    public string Icon => "icon-grid";
    public IReadOnlyList<string> Keywords { get; } = ["feature", "grid", "benefits", "icons"];
    public string ContentSchemaReference => "umbfy.content.feature-grid/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.FeatureGridContent;
    public string SettingsElementAlias => ComponentSchemaAliases.FeatureGridSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("icon-top", "Icon Top", "Icon above each title, in columns."),
        new("icon-left", "Icon Left", "Icon beside each feature's text, in columns."),
        new("bordered", "Bordered Cards", "Each feature in an outlined card."),
        new("minimal", "Minimal List", "A compact list: a small icon beside each title, a divider between features."),
        new("featured-first", "Featured First", "The first feature leads in a highlighted panel, the rest around it."),
    ];
    public string DefaultVariantId => "icon-top";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:feature-grid", "component:button-group"];
    public string ViewFolder => "FeatureGrid";
    public int CatalogSortOrder => 30;
}

public sealed class CardGridComponent : IComponentDescriptor
{
    public static CardGridComponent Instance { get; } = new();
    public string Id => StarterKitConstants.CardGridComponentId;
    public string Name => "Card Grid";
    public string Category => ComponentCategory.CardsAndListings.Id;
    public string Description => "Curated or referenced content cards.";
    public string Icon => "icon-thumbnail-list";
    public IReadOnlyList<string> Keywords { get; } = ["card", "grid", "listing", "services"];
    public string ContentSchemaReference => "umbfy.content.card-grid/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.CardGridContent;
    public string SettingsElementAlias => ComponentSchemaAliases.CardGridSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("standard", "Standard", "Balanced card layout."),
        new("image-top", "Image Top", "Media above text."),
        new("image-side", "Image Side", "Inset image beside the text on wide cards (two columns or fewer); on top when narrow."),
        new("horizontal", "Horizontal", "Image edge to edge beside the text on wide cards; on top when narrow."),
        new("featured", "Featured", "Emphasized first card."),
        new("minimal", "Minimal", "Text-forward cards."),
        new("bento", "Bento", "A tiled layout: a large lead card, a wide card and smaller tiles, repeating every six cards. Even cards on phones."),
    ];
    public string DefaultVariantId => "standard";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:card-grid", "component:button-group"];
    public string ViewFolder => "CardGrid";
    public int CatalogSortOrder => 40;
}

public sealed class ContentMediaComponent : IComponentDescriptor
{
    public static ContentMediaComponent Instance { get; } = new();
    public string Id => StarterKitConstants.ContentMediaComponentId;
    public string Name => "Content + Media";
    public string Category => ComponentCategory.ContentAndText.Id;
    public string Description => "Rich text with media split layouts.";
    public string Icon => "icon-picture";
    public IReadOnlyList<string> Keywords { get; } = ["content", "media", "split", "rich text"];
    public string ContentSchemaReference => "umbfy.content.content-media/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.ContentMediaContent;
    public string SettingsElementAlias => ComponentSchemaAliases.ContentMediaSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("image-right", "Image Right", "Text on the left, the image or video on the right."),
        new("image-left", "Image Left", "The image or video on the left, text on the right."),
        new("image-top", "Image Top", "A wide image or video above the text."),
        new("image-bottom", "Image Bottom", "The text first, then a wide image or video below it."),
        new("overlapping", "Overlapping", "A raised text card overlapping a large image."),
        new("contained", "Contained Media", "Text beside the image, which sits in a tinted frame."),
        new("split-screen-right", "Split Screen — Image Right", "The image fills the right half of the section, up to the screen edge."),
        new("split-screen-left", "Split Screen — Image Left", "The image fills the left half of the section, up to the screen edge."),
        new("background", "Image Background", "The image fills the section behind a text card."),
    ];
    public string DefaultVariantId => "image-right";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:content-media", "component:button-group"];
    public string ViewFolder => "ContentMedia";
    public int CatalogSortOrder => 21;
}

public sealed class CtaBannerComponent : IComponentDescriptor
{
    public static CtaBannerComponent Instance { get; } = new();
    public string Id => StarterKitConstants.CtaBannerComponentId;
    public string Name => "CTA Banner";
    public string Category => ComponentCategory.ConversionAndCta.Id;
    public string Description => "Conversion banner with reusable Button Group.";
    public string Icon => "icon-trophy";
    public IReadOnlyList<string> Keywords { get; } = ["cta", "banner", "conversion", "call to action"];
    public string ContentSchemaReference => "umbfy.content.cta-banner/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.CtaBannerContent;
    public string SettingsElementAlias => ComponentSchemaAliases.CtaBannerSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("centered", "Centered", "Copy and buttons centred, with the image below."),
        new("horizontal", "Horizontal", "One row: copy on the left, buttons on the right. No image."),
        new("split", "Split", "Copy and buttons beside the image (centred without one)."),
        new("full-background", "Full Background", "The image fills the band behind light text, under a dark overlay."),
        new("compact", "Compact", "A slim one-row strip with tighter spacing. No image."),
    ];
    public string DefaultVariantId => "centered";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults with { Alignment = "center" };
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:cta-banner", "component:button-group"];
    public string ViewFolder => "CtaBanner";
    public int CatalogSortOrder => 60;
}

public sealed class FaqAccordionComponent : IComponentDescriptor
{
    public static FaqAccordionComponent Instance { get; } = new();
    public string Id => StarterKitConstants.FaqAccordionComponentId;
    public string Name => "Accordion / FAQ";
    public string Category => ComponentCategory.ContentAndText.Id;
    public string Description => "Questions and answers, or any content that opens on demand. Can mark itself up as an FAQ for search engines.";
    public string Icon => "icon-help-alt";
    public IReadOnlyList<string> Keywords { get; } = ["faq", "accordion", "questions", "collapse", "expand"];
    public string ContentSchemaReference => "umbfy.content.faq/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.FaqContent;
    public string SettingsElementAlias => ComponentSchemaAliases.FaqSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("single-column", "List", "Items one under another, divided by lines, at a readable width."),
        new("two-column", "Two Columns", "Items in two columns on wide screens (one on phones). Good for many short questions."),
        new("bordered", "Cards", "Each item in its own card; the open item stands out."),
        new("minimal", "Minimal", "No lines or cards: the questions in bold with a small toggle. For quiet pages."),
        new("split", "Side by Side", "The heading, introduction and buttons in a column beside the items (stacked on phones)."),
        new("numbered", "Numbered", "Each item with its number (01, 02…), e.g. for steps or a policy."),
    ];
    public string DefaultVariantId => "single-column";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.Standard;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:faq"];
    public string ViewFolder => "FaqAccordion";
    public int CatalogSortOrder => 25;
}

public sealed class TestimonialsComponent : IComponentDescriptor
{
    public static TestimonialsComponent Instance { get; } = new();
    public string Id => StarterKitConstants.TestimonialsComponentId;
    public string Name => "Testimonials";
    public string Category => ComponentCategory.CardsAndListings.Id;
    public string Description => "Customer quotes and social proof.";
    public string Icon => "icon-chat";
    public IReadOnlyList<string> Keywords { get; } = ["testimonial", "quote", "review"];
    public string ContentSchemaReference => "umbfy.content.testimonials/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.TestimonialsContent;
    public string SettingsElementAlias => ComponentSchemaAliases.TestimonialsSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("grid", "Grid", "Quotes in cards, side by side."),
        new("single", "Single Quote", "One large centred quote (more quotes follow it, one under another)."),
        new("highlighted", "Highlighted Quote", "The first quote leads full width on the brand colour; the rest in cards below."),
        new("featured-card", "Featured Card", "Raised cards with a large quote mark and an accent edge."),
        new("carousel", "Carousel", "Quotes in a row that scrolls sideways, with previous / next buttons (also swipe, trackpad or keyboard)."),
        new("masonry", "Wall of Quotes", "Cards of different heights packed in columns: good for many short quotes."),
        new("split", "Photo Spotlight", "A large photo of the person beside each quote (the avatar); without a photo, a large quote."),
        new("minimal", "Minimal List", "No cards: quotes with an accent line, in columns."),
    ];
    public string DefaultVariantId => "grid";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.Standard;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:testimonials"];
    public string ViewFolder => "Testimonials";
    public int CatalogSortOrder => 45;
}

public sealed class StatisticsComponent : IComponentDescriptor
{
    public static StatisticsComponent Instance { get; } = new();
    public string Id => StarterKitConstants.StatisticsComponentId;
    public string Name => "Statistics";
    public string Category => ComponentCategory.ContentAndText.Id;
    public string Description => "Key figures with labels, in six styles, with an optional count-up.";
    public string Icon => "icon-chart";
    public IReadOnlyList<string> Keywords { get; } = ["stats", "counters", "metrics", "numbers"];
    public string ContentSchemaReference => "umbfy.content.statistics/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.StatisticsContent;
    public string SettingsElementAlias => ComponentSchemaAliases.StatisticsSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("grid", "Grid", "Figures in even columns, centred. Set the columns per device in Grid Layout."),
        new("inline", "Row", "A compact row of figures that wraps on small screens. Good under a hero."),
        new("cards", "Cards", "Each figure in its own card."),
        new("highlighted", "Brand Band", "The figures on a band in the brand colour."),
        new("divided", "Divided", "Figures side by side, separated by thin lines; stacked with lines between on phones."),
        new("split", "Side by Side", "Heading, introduction and buttons beside a two-column block of figures."),
    ];
    public string DefaultVariantId => "grid";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.Standard;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:statistics"];
    public string ViewFolder => "Statistics";
    public int CatalogSortOrder => 22;
}

public sealed class LogoCloudComponent : IComponentDescriptor
{
    public static LogoCloudComponent Instance { get; } = new();
    public string Id => StarterKitConstants.LogoCloudComponentId;
    public string Name => "Logo Cloud";
    public string Category => ComponentCategory.CardsAndListings.Id;
    public string Description => "Client or partner logos in seven styles, with colour and size choices.";
    public string Icon => "icon-pictures-alt-2";
    public IReadOnlyList<string> Keywords { get; } = ["logo", "brands", "partners", "customers"];
    public string ContentSchemaReference => "umbfy.content.logo-cloud/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.LogoCloudContent;
    public string SettingsElementAlias => ComponentSchemaAliases.LogoCloudSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("static-grid", "Grid", "Logos in even columns, centred. Set the columns per device in Grid Layout."),
        new("inline-row", "Row", "One row spread across the width; scrolls sideways on phones."),
        new("bordered", "Bordered Grid", "Each logo in a cell of a ruled grid."),
        new("muted", "Faded", "Softened logos in a centred wrap, for a quiet trust line."),
        new("marquee", "Scrolling Row", "Logos glide past in a loop, with a Pause switch. Still under reduced motion."),
        new("cards", "Tiles", "Each logo on its own tile."),
        new("split", "Side by Side", "Heading, introduction and buttons beside the logos."),
    ];
    public string DefaultVariantId => "static-grid";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.Standard;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:logo-cloud"];
    public string ViewFolder => "LogoCloud";
    public int CatalogSortOrder => 46;
}

public sealed class PricingTableComponent : IComponentDescriptor
{
    public static PricingTableComponent Instance { get; } = new();
    public string Id => StarterKitConstants.PricingTableComponentId;
    public string Name => "Pricing Table";
    public string Category => ComponentCategory.ConversionAndCta.Id;
    public string Description => "Typed pricing plans with feature lists and CTAs.";
    public string Icon => "icon-bill";
    public IReadOnlyList<string> Keywords { get; } = ["pricing", "plans", "subscription"];
    public string ContentSchemaReference => "umbfy.content.pricing/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.PricingContent;
    public string SettingsElementAlias => ComponentSchemaAliases.PricingSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("three-plans", "Cards", "Plans in equal cards side by side, one column per plan (up to four in a row)."),
        new("two-plans", "Spotlight", "Cards, with the highlighted plan raised on the brand colour."),
        new("comparison", "Comparison Table", "Plans as columns and every feature as a row, ticked per plan. \"Storage: 10 GB\" lines show the value."),
        new("compact", "List", "One plan per row: name, features, price and button. Good for many plans or add-ons."),
        new("single", "Single Plan", "One plan at full width: features in two columns beside a price box. More plans follow, one under another."),
        new("minimal", "Minimal", "No cards: plans in columns divided by lines, the highlighted plan marked with an accent."),
    ];
    public string DefaultVariantId => "three-plans";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:pricing", "component:button-group"];
    public string ViewFolder => "PricingTable";
    public int CatalogSortOrder => 61;
}

public sealed class ImageGalleryComponent : IComponentDescriptor
{
    public static ImageGalleryComponent Instance { get; } = new();
    public string Id => StarterKitConstants.ImageGalleryComponentId;
    public string Name => "Image Gallery";
    public string Category => ComponentCategory.MediaAndGalleries.Id;
    public string Description => "Images in a grid, masonry, mosaic or carousel, with an optional lightbox.";
    public string Icon => "icon-pictures-alt";
    public IReadOnlyList<string> Keywords { get; } = ["gallery", "images", "photos"];
    public string ContentSchemaReference => "umbfy.content.image-gallery/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.ImageGalleryContent;
    public string SettingsElementAlias => ComponentSchemaAliases.ImageGallerySettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("grid", "Grid", "Images of one shape in even columns."),
        new("masonry", "Masonry", "Each image keeps its own shape, in columns like a pinboard."),
        new("featured", "Featured First", "The first image large, the rest beside and below it."),
        new("carousel", "Carousel", "One row that scrolls sideways (swipe, trackpad or keyboard), with previous / next buttons."),
        new("mosaic", "Mosaic", "One large tile and four small ones, repeating and switching sides; captions on the images."),
    ];
    public string DefaultVariantId => "grid";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:image-gallery"];
    public string ViewFolder => "ImageGallery";
    public int CatalogSortOrder => 50;
}

public sealed class IconListComponent : IComponentDescriptor
{
    public static IconListComponent Instance { get; } = new();
    public string Id => StarterKitConstants.IconListComponentId;
    public string Name => "Icon List";
    public string Category => ComponentCategory.FeaturesAndBenefits.Id;
    public string Description => "Short points with an icon each: benefits, features, what's included.";
    public string Icon => "icon-checkbox";
    public IReadOnlyList<string> Keywords { get; } = ["icon", "list", "checklist", "benefits"];
    public string ContentSchemaReference => "umbfy.content.icon-list/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.IconListContent;
    public string SettingsElementAlias => ComponentSchemaAliases.IconListSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("vertical", "List", "One item per row, icon beside the text."),
        new("two-column", "Two Columns", "Items in two columns (one on phones)."),
        new("inline", "Chips", "Short items as rounded chips in a row; descriptions hidden."),
        new("checklist", "Checklist", "A green tick before each item instead of its icon."),
        new("grid", "Icon Grid", "Icon above a centred title and text, in columns."),
        new("divided", "Divided Rows", "One item per row with a line between rows."),
        new("split", "Side by Side", "Heading, introduction and buttons beside the items."),
    ];
    public string DefaultVariantId => "vertical";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:icon-list"];
    public string ViewFolder => "IconList";
    public int CatalogSortOrder => 31;
}

public sealed class RelatedContentComponent : IComponentDescriptor
{
    public static RelatedContentComponent Instance { get; } = new();
    public string Id => StarterKitConstants.RelatedContentComponentId;
    public string Name => "Page Listing";
    public string Category => ComponentCategory.CardsAndListings.Id;
    public string Description => "Lists pages automatically (the pages below a page) or hand-picked: news, blog posts, services.";
    public string Icon => "icon-documents";
    public IReadOnlyList<string> Keywords { get; } = ["page listing", "related", "news", "blog", "articles", "latest posts", "cards"];
    public string ContentSchemaReference => "umbfy.content.related/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.RelatedContent;
    public string SettingsElementAlias => ComponentSchemaAliases.RelatedContentSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("standard", "Cards", "A card per page: image, date, title and excerpt."),
        new("compact", "Compact Cards", "Smaller cards with a short image, for longer lists."),
        new("list", "List", "One page per row: a small image beside the date, title and excerpt."),
        new("featured", "Featured First", "The first page large, the rest as cards beside and below it. Good for the latest news."),
        new("minimal", "Titles Only", "A plain list of titles with dates, no images. Good for sidebars and archives."),
    ];
    public string DefaultVariantId => "standard";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:related-content", "component:card-grid"];
    public string ViewFolder => "RelatedContent";
    public int CatalogSortOrder => 47;
}

public sealed class VideoEmbedComponent : IComponentDescriptor
{
    public static VideoEmbedComponent Instance { get; } = new();
    public string Id => StarterKitConstants.VideoEmbedComponentId;
    public string Name => "Video Embed";
    public string Category => ComponentCategory.MediaAndGalleries.Id;
    public string Description => "A video file from Media, or YouTube / Vimeo in a safe player that loads on play.";
    public string Icon => "icon-video";
    public IReadOnlyList<string> Keywords { get; } = ["video", "youtube", "vimeo", "embed", "mp4"];
    public string ContentSchemaReference => "umbfy.content.video-embed/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.VideoEmbedContent;
    public string SettingsElementAlias => ComponentSchemaAliases.VideoEmbedSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("responsive", "Full Width", "The player across the container, under the heading."),
        new("contained", "Centred", "A narrower player in the middle, for talking heads and short clips."),
        new("split", "Text Beside", "Heading, description and buttons on the left, the video on the right."),
        new("split-reverse", "Video First", "The video on the left, heading, description and buttons on the right."),
    ];
    public string DefaultVariantId => "responsive";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons | ComponentCapability.SupportsTracking;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:video-embed"];
    public string ViewFolder => "VideoEmbed";
    public int CatalogSortOrder => 51;
}

public sealed class TabsComponent : IComponentDescriptor
{
    public static TabsComponent Instance { get; } = new();
    public string Id => StarterKitConstants.TabsComponentId;
    public string Name => "Tabs";
    public string Category => ComponentCategory.ContentAndText.Id;
    public string Description => "Content in tabs: text, an image and buttons per tab. Keyboard accessible, linkable by anchor.";
    public string Icon => "icon-layout-list";
    public IReadOnlyList<string> Keywords { get; } = ["tabs", "panels", "sections"];
    public string ContentSchemaReference => "umbfy.content.tabs/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.TabsContent;
    public string SettingsElementAlias => ComponentSchemaAliases.TabsSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("horizontal", "Underline", "Tabs in a row above the content, the active one underlined. The row scrolls sideways on phones."),
        new("vertical", "Side Tabs", "Tabs in a column beside the content (in a row on phones)."),
        new("pills", "Pills", "Rounded tabs; the active one filled with the primary colour."),
        new("boxed", "Boxed", "Folder tabs joined to a framed content panel."),
        new("segmented", "Segmented", "A centred switch of equal options in a track, like a toggle. Best for two to four tabs."),
    ];
    public string DefaultVariantId => "horizontal";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.Standard;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:tabs", "component:tabs-js"];
    public string ViewFolder => "Tabs";
    public int CatalogSortOrder => 26;
}

public sealed class TeamComponent : IComponentDescriptor
{
    public static TeamComponent Instance { get; } = new();
    public string Id => StarterKitConstants.TeamComponentId;
    public string Name => "Team";
    public string Category => ComponentCategory.CardsAndListings.Id;
    public string Description => "People with photo, name, role, a short bio and their social links.";
    public string Icon => "icon-users";
    public IReadOnlyList<string> Keywords { get; } = ["team", "people", "staff", "about"];
    public string ContentSchemaReference => "umbfy.content.team/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.TeamContent;
    public string SettingsElementAlias => ComponentSchemaAliases.TeamSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("grid", "Grid", "A photo above each name and role, in even columns."),
        new("cards", "Cards", "Each member on a card with padding and a border."),
        new("featured", "Featured First", "The first member large with the photo beside the bio, the rest in a grid below."),
        new("compact", "Compact", "Small photos, more per row, name and role only (no bio)."),
        new("circle", "Round Photos", "Round portraits above centred names."),
        new("list", "List", "One member per row: the photo beside the name, role, bio and links."),
        new("split", "Side by Side", "Heading, introduction and buttons beside the members."),
    ];
    public string DefaultVariantId => "grid";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.Standard;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:team"];
    public string ViewFolder => "Team";
    public int CatalogSortOrder => 48;
}

public sealed class ProcessComponent : IComponentDescriptor
{
    public static ProcessComponent Instance { get; } = new();
    public string Id => StarterKitConstants.ProcessComponentId;
    public string Name => "Process";
    public string Category => ComponentCategory.FeaturesAndBenefits.Id;
    public string Description => "Steps for how it works, onboarding or a project timeline.";
    public string Icon => "icon-ordered-list";
    public IReadOnlyList<string> Keywords { get; } = ["process", "steps", "how it works", "timeline"];
    public string ContentSchemaReference => "umbfy.content.process/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.ProcessContent;
    public string SettingsElementAlias => ComponentSchemaAliases.ProcessSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("numbered", "Numbered List", "Steps under each other, each with its number beside it."),
        new("horizontal", "Steps in a Row", "Steps side by side, joined by a line; under each other on phones."),
        new("vertical", "Timeline", "Steps on a vertical line with a marker for each."),
        new("cards", "Cards", "Each step on a card, in columns."),
        new("icons", "Icons", "Each step led by its icon on a tile (the number when a step has no icon)."),
        new("alternating", "Zigzag Timeline", "Steps alternate left and right of a centre line; one line on phones."),
        new("split", "Side by Side", "Heading, introduction and buttons beside the steps."),
    ];
    public string DefaultVariantId => "numbered";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.Standard;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:process"];
    public string ViewFolder => "Process";
    public int CatalogSortOrder => 32;
}

public sealed class CountdownComponent : IComponentDescriptor
{
    public static CountdownComponent Instance { get; } = new();
    public string Id => StarterKitConstants.CountdownComponentId;
    public string Name => "Countdown";
    public string Category => ComponentCategory.ConversionAndCta.Id;
    public string Description => "Live countdown to a launch, event or deadline.";
    public string Icon => "icon-timer";
    public IReadOnlyList<string> Keywords { get; } = ["countdown", "timer", "launch", "event", "deadline"];
    public string ContentSchemaReference => "umbfy.content.countdown/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.CountdownContent;
    public string SettingsElementAlias => ComponentSchemaAliases.CountdownSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("stacked", "Large Numbers", "Big numbers with their labels underneath, in a row."),
        new("inline", "Inline", "Smaller numbers with the label beside each."),
        new("cards", "Cards", "Each unit on its own card."),
        new("minimal", "Minimal", "Numbers separated by colons, labels small."),
        new("banner", "Banner", "One strip: heading and buttons on the left, the timer on the right. Good for sales and launches."),
        new("split", "Side by Side", "Heading, description and buttons beside a large timer on cards."),
    ];
    public string DefaultVariantId => "stacked";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults with { Alignment = "center" };
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:countdown", "component:countdown-js"];
    public string ViewFolder => "Countdown";
    public int CatalogSortOrder => 62;
}

public sealed class MapComponent : IComponentDescriptor
{
    public static MapComponent Instance { get; } = new();
    public string Id => StarterKitConstants.MapComponentId;
    public string Name => "Map & Location";
    public string Category => ComponentCategory.MediaAndGalleries.Id;
    public string Description => "An OpenStreetMap or Google map with the address, phone, opening hours and directions. Loads only when the visitor asks.";
    public string Icon => "icon-map-location";
    public IReadOnlyList<string> Keywords { get; } = ["map", "location", "address", "directions", "google maps", "openstreetmap", "contact", "find us"];
    public string ContentSchemaReference => "umbfy.content.map/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.MapContent;
    public string SettingsElementAlias => ComponentSchemaAliases.MapSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("split", "Map Beside Details", "Address, contact details, opening hours and buttons on one side, the map on the other."),
        new("split-reverse", "Map First", "The map on the left, the details on the right. The details still come first on phones."),
        new("banner", "Map Banner", "The map across the full width of the page, with the heading and details on a card over it (under it on phones)."),
        new("overlay", "Map with Card", "The map in the page width with the details on a card over its corner."),
        new("stacked", "Map Above Details", "The map, then the details in columns underneath."),
        new("map-only", "Map Only", "Just the heading and the map."),
    ];
    public string DefaultVariantId => "split";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:map", "component:embed-js"];
    public string ViewFolder => "Map";
    public int CatalogSortOrder => 53;
}

public sealed class EmbedComponent : IComponentDescriptor
{
    public static EmbedComponent Instance { get; } = new();
    public string Id => StarterKitConstants.EmbedComponentId;
    public string Name => "Safe Embed";
    public string Category => ComponentCategory.MediaAndGalleries.Id;
    public string Description => "A booking widget, form, dashboard or other page from an approved provider, in a sandboxed frame that loads when the visitor asks.";
    public string Icon => "icon-code";
    public IReadOnlyList<string> Keywords { get; } = ["embed", "iframe", "widget", "calendly", "typeform", "form", "booking", "dashboard"];
    public string ContentSchemaReference => "umbfy.content.embed/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.EmbedContent;
    public string SettingsElementAlias => ComponentSchemaAliases.EmbedSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("contained", "Centred", "Heading and the embedded content centred, in a readable width."),
        new("wide", "Page Width", "The embedded content across the page width."),
        new("split", "Text Beside", "Heading, description and buttons beside the embedded content (above it on phones)."),
    ];
    public string DefaultVariantId => "contained";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:embed", "component:embed-js"];
    public string ViewFolder => "Embed";
    public int CatalogSortOrder => 54;
}

public sealed class HtmlEmbedComponent : IComponentDescriptor
{
    public static HtmlEmbedComponent Instance { get; } = new();
    public string Id => StarterKitConstants.HtmlEmbedComponentId;
    public string Name => "HTML Embed";
    public string Category => ComponentCategory.MediaAndGalleries.Id;
    public string Description => "A provider's widget code (weather, reviews, booking, maps), scripts included, run in an isolated frame that loads when the visitor asks.";
    public string Icon => "icon-code";
    public IReadOnlyList<string> Keywords { get; } = ["embed", "html", "script", "widget", "iframe", "weather", "reviews", "code"];
    public string ContentSchemaReference => "umbfy.content.html-embed/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.HtmlEmbedContent;
    public string SettingsElementAlias => ComponentSchemaAliases.HtmlEmbedSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("contained", "Centred", "Heading and the widget centred, in a readable width."),
        new("wide", "Page Width", "The widget across the page width."),
        new("split", "Text Beside", "Heading, description and buttons beside the widget (above it on phones)."),
    ];
    public string DefaultVariantId => "contained";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:embed", "component:embed-js"];
    public string ViewFolder => "HtmlEmbed";
    public int CatalogSortOrder => 55;
}

public sealed class SiteMapComponent : IComponentDescriptor
{
    public static SiteMapComponent Instance { get; } = new();
    public string Id => StarterKitConstants.SiteMapComponentId;
    public string Name => "Site Map";
    public string Category => ComponentCategory.CardsAndListings.Id;
    public string Description => "Every page of the website (or of one section) as a list of links for visitors: an HTML sitemap.";
    public string Icon => "icon-sitemap";
    public IReadOnlyList<string> Keywords { get; } = ["sitemap", "site map", "pages", "index", "navigation", "seo", "all pages"];
    public string ContentSchemaReference => "umbfy.content.site-map/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.SiteMapContent;
    public string SettingsElementAlias => ComponentSchemaAliases.SiteMapSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("tree", "Nested List", "Pages as an indented list, sub-pages under their section."),
        new("sections", "Sections in Columns", "Each top-level page heads a column with its sub-pages below it."),
        new("inline", "Inline Links", "Each level as a row of links. Good for a short site or a footer-style index."),
    ];
    public string DefaultVariantId => "tree";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:site-map"];
    public string ViewFolder => "SiteMap";
    public int CatalogSortOrder => 48;
}

public sealed class CodeBlockComponent : IComponentDescriptor
{
    public static CodeBlockComponent Instance { get; } = new();
    public string Id => StarterKitConstants.CodeComponentId;
    public string Name => "Code Block";
    public string Category => ComponentCategory.ContentAndText.Id;
    public string Description => "Code shown as text with its language, optional line numbers and a copy button. It is never run.";
    public string Icon => "icon-brackets";
    public IReadOnlyList<string> Keywords { get; } = ["code", "snippet", "developer", "docs", "example", "copy"];
    public string ContentSchemaReference => "umbfy.content.code/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.CodeContent;
    public string SettingsElementAlias => ComponentSchemaAliases.CodeSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("dark", "Dark Panel", "Light code on a dark panel, like most code editors."),
        new("light", "Light Panel", "Dark code on a light, tinted panel."),
        new("split", "Text Beside Code", "Heading, description and buttons beside the code (above it on phones)."),
    ];
    public string DefaultVariantId => "dark";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:code", "component:code-js"];
    public string ViewFolder => "CodeBlock";
    public int CatalogSortOrder => 46;
}

public sealed class ScheduleComponent : IComponentDescriptor
{
    public static ScheduleComponent Instance { get; } = new();
    public string Id => StarterKitConstants.ScheduleComponentId;
    public string Name => "Schedule";
    public string Category => ComponentCategory.ContentAndText.Id;
    public string Description => "Event agenda by day: times, sessions, tracks, rooms, speakers and links.";
    public string Icon => "icon-calendar-alt";
    public IReadOnlyList<string> Keywords { get; } = ["schedule", "agenda", "event", "sessions", "conference"];
    public string ContentSchemaReference => "umbfy.content.schedule/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.ScheduleContent;
    public string SettingsElementAlias => ComponentSchemaAliases.ScheduleSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("list", "List", "Time beside each session, days as headings."),
        new("days", "Day Tabs", "One day at a time, with a tab per day."),
        new("cards", "Cards", "Each session on a card."),
        new("compact", "Compact", "A dense timetable without descriptions."),
        new("timeline", "Timeline", "Sessions on a vertical line, the time above each."),
    ];
    public string DefaultVariantId => "list";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:schedule", "component:tabs-js"];
    public string ViewFolder => "Schedule";
    public int CatalogSortOrder => 27;
}

public sealed class CaseStudyComponent : IComponentDescriptor
{
    public static CaseStudyComponent Instance { get; } = new();
    public string Id => StarterKitConstants.CaseStudyComponentId;
    public string Name => "Case Studies";
    public string Category => ComponentCategory.CardsAndListings.Id;
    public string Description => "Portfolio projects with image, client, a key result and a summary.";
    public string Icon => "icon-picture";
    public IReadOnlyList<string> Keywords { get; } = ["case study", "portfolio", "projects", "work"];
    public string ContentSchemaReference => "umbfy.content.case-study/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.CaseStudyContent;
    public string SettingsElementAlias => ComponentSchemaAliases.CaseStudySettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("grid", "Grid", "Project cards in even columns: image, category, title, result and summary."),
        new("featured", "Featured First", "The first project large with its image beside the text, the rest in a grid."),
        new("alternating", "Alternating Rows", "One project per row, the image switching sides."),
        new("compact", "Compact", "Smaller tiles without the summary."),
        new("overlay", "Text on Image", "Category, title and result over the image on a dark fade."),
        new("carousel", "Carousel", "A row of projects that scrolls sideways (swipe, scroll or use the keyboard)."),
    ];
    public string DefaultVariantId => "grid";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:case-study"];
    public string ViewFolder => "CaseStudy";
    public int CatalogSortOrder => 49;
}

public sealed class InstagramFeedComponent : IComponentDescriptor
{
    public static InstagramFeedComponent Instance { get; } = new();
    public string Id => StarterKitConstants.InstagramFeedComponentId;
    public string Name => "Instagram Feed";
    public string Category => ComponentCategory.MediaAndGalleries.Id;
    public string Description => "Authorized Instagram posts and Reels in a grid, carousel or masonry layout.";
    public string Icon => "icon-picture";
    public IReadOnlyList<string> Keywords { get; } = ["instagram", "social", "feed", "reels"];
    public string ContentSchemaReference => "umbfy.content.instagram-feed/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.InstagramFeedContent;
    public string SettingsElementAlias => ComponentSchemaAliases.InstagramFeedSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("grid", "Grid", "Posts in even responsive columns."),
        new("carousel", "Carousel", "A horizontal row with previous / next controls."),
        new("masonry", "Masonry", "Mixed-height tiles in columns."),
    ];
    public string DefaultVariantId => "grid";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => Mc.WithButtons;
    public ComponentAppearanceSettings DefaultAppearance => Mc.Defaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:instagram-feed"];
    public string ViewFolder => "InstagramFeed";
    public int CatalogSortOrder => 56;
}

/// <summary>Registers all SK-07 marketing components onto the shared registry.</summary>
public static class MarketingComponentRegistration
{
    public static IReadOnlyList<IComponentDescriptor> All { get; } =
    [
        FeatureGridComponent.Instance,
        CardGridComponent.Instance,
        ContentMediaComponent.Instance,
        CtaBannerComponent.Instance,
        FaqAccordionComponent.Instance,
        TestimonialsComponent.Instance,
        StatisticsComponent.Instance,
        LogoCloudComponent.Instance,
        PricingTableComponent.Instance,
        ImageGalleryComponent.Instance,
        InstagramFeedComponent.Instance,
        IconListComponent.Instance,
        RelatedContentComponent.Instance,
        VideoEmbedComponent.Instance,
        TabsComponent.Instance,
        TeamComponent.Instance,
        ProcessComponent.Instance,
        CountdownComponent.Instance,
        MapComponent.Instance,
        EmbedComponent.Instance,
        HtmlEmbedComponent.Instance,
        SiteMapComponent.Instance,
        CodeBlockComponent.Instance,
        ScheduleComponent.Instance,
        CaseStudyComponent.Instance,
    ];

    public static void RegisterAll(IComponentRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        foreach (IComponentDescriptor component in All)
        {
            if (!registry.TryGet(component.Id, out _))
            {
                registry.Register(component);
            }
        }
    }
}
