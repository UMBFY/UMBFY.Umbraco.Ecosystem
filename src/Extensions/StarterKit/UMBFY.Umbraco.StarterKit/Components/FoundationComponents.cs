using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>SK-06 Header — site-scoped global component.</summary>
public sealed class HeaderComponent : IComponentDescriptor
{
    public static HeaderComponent Instance { get; } = new();
    public string Id => StarterKitConstants.HeaderComponentId;
    public string Name => "Header";
    public string Category => ComponentCategory.NavigationAndGlobal.Id;
    public string Description => "Site header with logo, navigation, and optional CTA.";
    public string Icon => "icon-navigation";
    public IReadOnlyList<string> Keywords { get; } = ["header", "nav", "logo", "global"];
    public string ContentSchemaReference => "umbfy.content.header/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    // Configured on Header nodes (Navigation folder) and Site Settings › Header & Menu, not as a block.
    public string ContentElementAlias => SiteBuilderAliases.HeaderDocumentType;
    public string SettingsElementAlias => SiteBuilderAliases.HeaderDocumentType;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("standard", "Classic", "Logo left, menu right, buttons at the end."),
        new("floating", "Floating", "A rounded bar floating over the page, with a shadow."),
        new("centered", "Centered Navigation", "Logo left, menu centred, buttons at the end."),
        new("split", "Centered Logo", "Logo in the middle with the menu split around it (editorial)."),
        new("minimal", "Minimal", "Compact bar, up to four menu entries, one focused button."),
        new("overlay", "Overlay", "Transparent over the opening Hero, solid after scrolling."),
        new("landing", "Landing", "Logo and buttons only, no menu (landing pages)."),
        new("navbar", "Navbar", "Full-width bar with a thin bottom border — sticky product/marketing header."),
    ];
    public string DefaultVariantId => "standard";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities =>
        ComponentCapability.SupportsVariants | ComponentCapability.SupportsAppearanceTokens |
        ComponentCapability.SupportsButtonGroup | ComponentCapability.SupportsResponsive | ComponentCapability.Previewable;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults with
    {
        PaddingTokenId = "space.3",
        BackgroundTokenId = "color.surface",
    };
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:header", "component:navigation"];
    public string ViewFolder => "Header";
    public int CatalogSortOrder => 1;
}

/// <summary>SK-06 Navigation — reusable nav tree renderer.</summary>
public sealed class NavigationComponent : IComponentDescriptor
{
    public static NavigationComponent Instance { get; } = new();
    public string Id => StarterKitConstants.NavigationComponentId;
    public string Name => "Navigation";
    public string Category => ComponentCategory.NavigationAndGlobal.Id;
    public string Description => "Primary navigation with nested items and active states.";
    public string Icon => "icon-indent";
    public IReadOnlyList<string> Keywords { get; } = ["navigation", "menu", "links"];
    public string ContentSchemaReference => "umbfy.content.navigation/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    // Menus are Menu nodes (Navigation folder) and Site Settings › Header & Menu, not a block.
    public string ContentElementAlias => SiteBuilderAliases.MenuDocumentType;
    public string SettingsElementAlias => SiteBuilderAliases.MenuDocumentType;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("horizontal", "Horizontal", "Inline horizontal navigation."),
        new("dropdown", "Dropdown", "Dropdown nested items."),
        new("vertical", "Vertical", "Stacked vertical navigation."),
        new("mobile", "Mobile drawer", "Mobile navigation drawer."),
        new("mega", "Mega menu", "Wide panel with columns, descriptions, icons and a featured highlight (Menu item › Show as Mega Menu)."),
    ];
    public string DefaultVariantId => "horizontal";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities =>
        ComponentCapability.SupportsVariants | ComponentCapability.SupportsResponsive | ComponentCapability.Previewable;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:navigation"];
    public string ViewFolder => "Navigation";
    public int CatalogSortOrder => 2;
}

/// <summary>SK-06 Footer — site-scoped global component.</summary>
public sealed class FooterComponent : IComponentDescriptor
{
    public static FooterComponent Instance { get; } = new();
    public string Id => StarterKitConstants.FooterComponentId;
    public string Name => "Footer";
    public string Category => ComponentCategory.NavigationAndGlobal.Id;
    public string Description => "Site footer with brand, link groups, and social links.";
    public string Icon => "icon-footer";
    public IReadOnlyList<string> Keywords { get; } = ["footer", "legal", "social"];
    public string ContentSchemaReference => "umbfy.content.footer/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    // Configured on Footer nodes (Navigation folder) and Site Settings › Footer, not as a block.
    public string ContentElementAlias => SiteBuilderAliases.FooterDocumentType;
    public string SettingsElementAlias => SiteBuilderAliases.FooterDocumentType;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("simple", "Simple", "Single-row footer."),
        new("multi-column", "Multi-column", "Link groups in columns."),
        new("centered", "Centered", "Centered brand and links."),
        new("compact", "Compact", "Minimal legal row."),
        new("corporate", "Corporate", "Logo, link columns, contact details, social links and a legal bar."),
        new("agency", "Agency", "A large call-to-action statement, a prominent email and phone, service links and social links."),
        new("minimal", "Minimal", "A small footer: copyright and essential links."),
        new("product", "Product", "Link columns for products, documentation and support, with an optional newsletter signup."),
        new("campaign", "Campaign", "Conversion-focused: a strong call to action and compact legal information."),
    ];
    public string DefaultVariantId => "multi-column";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities =>
        ComponentCapability.SupportsVariants | ComponentCapability.SupportsAppearanceTokens |
        ComponentCapability.SupportsResponsive | ComponentCapability.Previewable;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults with
    {
        BackgroundTokenId = "color.surface-alt",
        TextTokenId = "color.text",
    };
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:footer"];
    public string ViewFolder => "Footer";
    public int CatalogSortOrder => 3;
}

/// <summary>SK-06 Branding / Logo.</summary>
public sealed class BrandingComponent : IComponentDescriptor
{
    public static BrandingComponent Instance { get; } = new();
    public string Id => StarterKitConstants.BrandingComponentId;
    public string Name => "Branding";
    public string Category => ComponentCategory.NavigationAndGlobal.Id;
    public string Description => "Logo and brand identity rendering.";
    public string Icon => "icon-picture";
    public IReadOnlyList<string> Keywords { get; } = ["logo", "brand", "identity"];
    public string ContentSchemaReference => "umbfy.content.branding/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.Branding;
    public string SettingsElementAlias => ComponentSchemaAliases.Branding;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("default", "Default", "Primary logo or text fallback."),
    ];
    public string DefaultVariantId => "default";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => ComponentCapability.Previewable | ComponentCapability.SupportsResponsive;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:branding"];
    public string ViewFolder => "Branding";
    public int CatalogSortOrder => 4;
}

/// <summary>SK-06 Hero section (Block Grid).</summary>
public sealed class HeroComponent : IComponentDescriptor
{
    public static HeroComponent Instance { get; } = new();
    public string Id => StarterKitConstants.HeroComponentId;
    public string Name => "Hero";
    public string Category => ComponentCategory.HeroesAndIntroductions.Id;
    public string Description => "Introductory hero with text, media, and button group.";
    public string Icon => "icon-picture";
    public IReadOnlyList<string> Keywords { get; } = ["hero", "banner", "intro", "cta"];
    public string ContentSchemaReference => "umbfy.content.hero/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.HeroContent;
    public string SettingsElementAlias => ComponentSchemaAliases.HeroSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("centered", "Centered Hero", "Centered text and actions."),
        new("split-left", "Split — Text Left", "Text left, media right."),
        new("split-right", "Split — Text Right", "Media left, text right."),
        new("background", "Background Image", "Text over an image or autoplaying muted video (file, YouTube, Vimeo)."),
        new("minimal", "Minimal Hero", "Compact text-only hero."),
        new("video", "Video Background", "Text over a looping muted video with an unmute control."),
        new("app-mock", "App Mockup", "Text beside a phone-framed product shot."),
        new("showcase", "Product Showcase", "Centered text and actions above a wide screenshot or video."),
        new("split-form", "Split with Form", "Text beside a contact form or newsletter signup (Content › Form)."),
    ];
    public string DefaultVariantId => "centered";

    /// <summary>Variants whose copy is centred by default (Style › Text alignment can still override it).</summary>
    internal static bool CentersText(string variantId) =>
        variantId.StartsWith("centered", StringComparison.Ordinal) || variantId is "background" or "video" or "showcase";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities =>
        ComponentCapability.SupportsVariants | ComponentCapability.SupportsAppearanceTokens |
        ComponentCapability.SupportsButtonGroup | ComponentCapability.SupportsResponsive |
        ComponentCapability.Previewable | ComponentCapability.SupportsTracking;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults with
    {
        PaddingTokenId = "space.8",
        Alignment = "center",
    };
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:hero", "component:button-group"];
    public string ViewFolder => "Hero";
    public int CatalogSortOrder => 5;
}

/// <summary>Hero Slider: several Hero blocks in one place, one shown at a time.</summary>
public sealed class HeroSliderComponent : IComponentDescriptor
{
    public static HeroSliderComponent Instance { get; } = new();
    public string Id => StarterKitConstants.HeroSliderComponentId;
    public string Name => "Hero Slider";
    public string Category => ComponentCategory.HeroesAndIntroductions.Id;
    public string Description => "Several heroes in one place, shown one at a time. Every slide is a full Hero with its own style, media and background.";
    public string Icon => "icon-pictures-alt-2";
    public IReadOnlyList<string> Keywords { get; } = ["hero", "slider", "carousel", "slideshow", "banner"];
    public string ContentSchemaReference => "umbfy.content.hero-slider/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.HeroSliderContent;
    public string SettingsElementAlias => ComponentSchemaAliases.HeroSliderSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("slide", "Slide", "Slides move sideways. Visitors can swipe."),
        new("fade", "Fade", "Slides fade into each other in place."),
        new("thumbnails", "Thumbnails", "A strip of preview pictures under the slide. Click one to open that slide."),
        new("thumbnails-side", "Thumbnails at the Side", "Preview pictures in a column next to the slide; a strip under it on phones and tablets."),
        new("preview", "Preview", "The previous and next slide show at the sides. Click one to open it."),
    ];
    public string DefaultVariantId => "slide";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities =>
        ComponentCapability.SupportsVariants | ComponentCapability.SupportsResponsive |
        ComponentCapability.SupportsNesting | ComponentCapability.Previewable;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:hero", "component:hero-slider"];
    public string ViewFolder => "HeroSlider";
    public int CatalogSortOrder => 7;
}

/// <summary>SK-06 Section Container.</summary>
public sealed class SectionContainerComponent : IComponentDescriptor
{
    public static SectionContainerComponent Instance { get; } = new();
    public string Id => StarterKitConstants.SectionContainerComponentId;
    public string Name => "Section Container";
    public string Category => ComponentCategory.LayoutAndStructure.Id;
    public string Description => "Reusable section wrapper with appearance settings.";
    public string Icon => "icon-layout";
    public IReadOnlyList<string> Keywords { get; } = ["section", "container", "layout"];
    public string ContentSchemaReference => "umbfy.content.section-container/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => SiteBuilderAliases.SectionBlock;
    public string SettingsElementAlias => SiteBuilderAliases.SectionBlockSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("default", "Default", "Standard section container."),
    ];
    public string DefaultVariantId => "default";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities =>
        ComponentCapability.SupportsAppearanceTokens | ComponentCapability.SupportsResponsive |
        ComponentCapability.SupportsNesting | ComponentCapability.Previewable;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:section-container"];
    public string ViewFolder => "SectionContainer";
    public int CatalogSortOrder => 20;
}

/// <summary>SK-06 Column Layout.</summary>
public sealed class ColumnsComponent : IComponentDescriptor
{
    public static ColumnsComponent Instance { get; } = new();
    public string Id => StarterKitConstants.ColumnsComponentId;
    public string Name => "Columns";
    public string Category => ComponentCategory.LayoutAndStructure.Id;
    public string Description => "Responsive multi-column layout.";
    public string Icon => "icon-thumbnail-list";
    public IReadOnlyList<string> Keywords { get; } = ["columns", "grid", "layout"];
    public string ContentSchemaReference => "umbfy.content.columns/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => SiteBuilderAliases.TwoColumnsBlock;
    public string SettingsElementAlias => SiteBuilderAliases.TwoColumnsSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        // #265: every variant here must be storable. The two-column block keeps its ratio in its own
        // "ratio" setting, so each of these ids maps to one of the ratios the renderer accepts, and
        // "three-equal" is the separate Three Columns block. A one-column or four-column layout has no
        // block behind it, so the catalogue no longer offers one.
        new("two-equal", "Two equal", "50/50 columns."),
        new("thirty-seventy", "33/67", "Narrow then wide."),
        new("seventy-thirty", "67/33", "Wide then narrow."),
        new("twenty-five-seventy-five", "25/75", "A sidebar then the main column."),
        new("seventy-five-twenty-five", "75/25", "The main column then a sidebar."),
        new("three-equal", "Three equal", "Three columns (the Three Columns block)."),
    ];
    public string DefaultVariantId => "two-equal";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities =>
        ComponentCapability.SupportsVariants | ComponentCapability.SupportsResponsive |
        ComponentCapability.SupportsNesting | ComponentCapability.Previewable;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:columns"];
    public string ViewFolder => "Columns";
    public int CatalogSortOrder => 21;
}

/// <summary>
/// SK-06 Button Group. This is the shared button editor other components use for their own button fields
/// (Header, Footer, Hero, CTA Banner...), not a block an editor adds to a page: #265 confirmed no
/// <c>umbfyButtonGroup</c> element type exists, so its description says where it is really used.
/// </summary>
public sealed class ButtonGroupComponent : IComponentDescriptor
{
    public static ButtonGroupComponent Instance { get; } = new();
    public string Id => StarterKitConstants.ButtonGroupComponentId;
    public string Name => "Button Group";
    public string Category => ComponentCategory.ConversionAndCta.Id;
    public string Description =>
        "Reusable multi-button group with independent styles. Configured inside another component's buttons "
        + "(Header, Footer, Hero, CTA Banner), not placed on a page on its own.";
    public string Icon => "icon-link";
    public IReadOnlyList<string> Keywords { get; } = ["button", "cta", "links", "actions"];
    public string ContentSchemaReference => "umbfy.content.button-group/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.ButtonGroup;
    public string SettingsElementAlias => ComponentSchemaAliases.ButtonGroup;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("default", "Default", "Inline button group."),
        new("stacked", "Stacked", "Vertical stack on all breakpoints."),
    ];
    public string DefaultVariantId => "default";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities =>
        ComponentCapability.SupportsButtonGroup | ComponentCapability.SupportsTracking |
        ComponentCapability.SupportsResponsive | ComponentCapability.Previewable;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:button-group"];
    public string ViewFolder => "ButtonGroup";
    public int CatalogSortOrder => 30;
}

/// <summary>SK-06 Social Links.</summary>
public sealed class SocialLinksComponent : IComponentDescriptor
{
    public static SocialLinksComponent Instance { get; } = new();
    public string Id => StarterKitConstants.SocialLinksComponentId;
    public string Name => "Social Links";
    public string Category => ComponentCategory.NavigationAndGlobal.Id;
    public string Description => "Reusable social link collection.";
    public string Icon => "icon-chat";
    public IReadOnlyList<string> Keywords { get; } = ["social", "share", "links"];
    public string ContentSchemaReference => "umbfy.content.social-links/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.SocialLink;
    public string SettingsElementAlias => ComponentSchemaAliases.SocialLink;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("default", "Default", "Inline social icons."),
    ];
    public string DefaultVariantId => "default";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => ComponentCapability.Previewable | ComponentCapability.SupportsTracking;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:social-links"];
    public string ViewFolder => "SocialLinks";
    public int CatalogSortOrder => 6;
}

/// <summary>SK-06 Breadcrumbs.</summary>
public sealed class BreadcrumbsComponent : IComponentDescriptor
{
    public static BreadcrumbsComponent Instance { get; } = new();
    public string Id => StarterKitConstants.BreadcrumbsComponentId;
    public string Name => "Breadcrumbs";
    public string Category => ComponentCategory.NavigationAndGlobal.Id;
    public string Description => "Hierarchy breadcrumbs from published content.";
    public string Icon => "icon-navigation-horizontal";
    public IReadOnlyList<string> Keywords { get; } = ["breadcrumb", "hierarchy", "path"];
    public string ContentSchemaReference => "umbfy.content.breadcrumbs/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.Breadcrumbs;
    public string SettingsElementAlias => ComponentSchemaAliases.Breadcrumbs;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new("default", "Default", "Standard breadcrumb trail."),
    ];
    public string DefaultVariantId => "default";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => ComponentCapability.Previewable;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:breadcrumbs"];
    public string ViewFolder => "Breadcrumbs";
    public int CatalogSortOrder => 7;
}

/// <summary>Registers all SK-06 foundation components onto the shared registry.</summary>
public static class FoundationComponentRegistration
{
    public static IReadOnlyList<IComponentDescriptor> All { get; } =
    [
        HeaderComponent.Instance,
        NavigationComponent.Instance,
        FooterComponent.Instance,
        BrandingComponent.Instance,
        HeroComponent.Instance,
        HeroSliderComponent.Instance,
        SectionContainerComponent.Instance,
        ColumnsComponent.Instance,
        ButtonGroupComponent.Instance,
        SocialLinksComponent.Instance,
        BreadcrumbsComponent.Instance,
        TextSectionComponent.Instance,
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
