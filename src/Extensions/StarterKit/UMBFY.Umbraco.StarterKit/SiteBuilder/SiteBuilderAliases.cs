namespace UMBFY.Umbraco.StarterKit.SiteBuilder;

/// <summary>
/// Stable aliases and keys for the Site Builder layer: page Document Types, compositions,
/// layout blocks, and the per-component variant Data Types.
/// Keys are fixed so installs are idempotent across environments.
/// </summary>
public static class SiteBuilderAliases
{
    public const string SchemaVersion = "starter-kit-site-builder-v66";

    // Document types
    public const string HomeDocumentType = "umbfyHome";
    public const string PageDocumentType = "umbfyPage";
    public const string SeoComposition = "umbfySeoComposition";
    public const string NavigationComposition = "umbfyNavigationComposition";
    public const string ArticleDocumentType = "umbfyArticle";

    // Website configuration (SK-08): a settings tree next to the sites, never routed.
    public const string SettingsRootDocumentType = "umbfyWebsiteSettings";
    public const string SiteSettingsDocumentType = "umbfySiteConfig";
    public const string GlobalSettingsDocumentType = "umbfyGlobalSettings";
    public const string SiteConfigurationComposition = "umbfySiteConfiguration";

    // Navigation, headers and footers (SK-08.2): reusable nodes under Site Settings / Global Defaults.
    public const string MenuDocumentType = "umbfyMenu";
    public const string HeaderDocumentType = "umbfyHeader";
    public const string FooterDocumentType = "umbfyFooter";
    public const string ThemeDocumentType = "umbfyTheme";
    public const string MenuItemElement = "umbfyMenuItem";
    public const string MenuSubItemElement = "umbfyMenuSubItem";
    public const string LayoutComposition = "umbfyLayoutComposition";

    // Global Configuration folders (SK-08.4.7): keep a site's navigation and designs apart from its settings.
    public const string NavigationFolderDocumentType = "umbfyNavigationFolder";
    public const string DesignsFolderDocumentType = "umbfyDesignsFolder";

    // Layout + utility blocks
    public const string SectionBlock = "umbfySection";
    public const string SectionBlockSettings = "umbfySectionSettings";
    public const string TwoColumnsBlock = "umbfyTwoColumns";
    public const string TwoColumnsSettings = "umbfyTwoColumnsSettings";
    public const string ThreeColumnsBlock = "umbfyThreeColumns";
    public const string ThreeColumnsSettings = "umbfyThreeColumnsSettings";
    public const string ImageBlock = "umbfyImage";
    public const string ImageBlockSettings = "umbfyImageSettings";
    public const string SpacerBlock = "umbfySpacer";
    public const string FooterColumnItem = "umbfyFooterColumn";
    public const string ContactFormBlock = "umbfyContactForm";
    public const string ContactFormSettings = "umbfyContactFormSettings";
    public const string SearchResultsBlock = "umbfySearchResults";
    public const string SearchResultsSettings = "umbfySearchResultsSettings";
    public const string NewsletterBlock = "umbfyNewsletterSignup";
    public const string NewsletterSettings = "umbfyNewsletterSignupSettings";

    /// <summary>Hero content: the embedded form (Split with Form).</summary>
    public const string HeroForm = "form";

    /// <summary>Hero Slider › Slides: Hero blocks with their own settings, rendered by the Hero's own mapper.</summary>
    public const string HeroSliderSlides = "slides";
    public const string HeroSliderLabel = "sliderLabel";
    public const string HeroSliderAutoplay = "autoplay";
    public const string HeroSliderControls = "controls";

    /// <summary>Content + Media › Video (0.83): a video file, YouTube or Vimeo shown in the media's place.</summary>
    public const string ContentMediaVideo = "video";

    // Block Grid area aliases
    public const string AreaContent = "content";
    public const string AreaLeft = "left";
    public const string AreaRight = "right";
    public const string AreaFirst = "first";
    public const string AreaSecond = "second";
    public const string AreaThird = "third";

    // Page properties
    public const string BlocksProperty = "blocks";
    public const string MetaTitle = "metaTitle";
    public const string MetaDescription = "metaDescription";
    public const string SocialImage = "socialImage";
    public const string NoIndex = "noIndex";

    // 0.102: sitemaps and structured data (SEO tab of every page; Site Settings › Website).
    public const string HideFromXmlSitemap = "hideFromXmlSitemap";
    public const string HideFromHtmlSitemap = "hideFromHtmlSitemap";
    public const string StructuredDataType = "structuredDataType";
    public const string StructuredDataExtra = "structuredData";
    public const string StructuredDataEnabled = "enableStructuredData";
    public const string SearchResultsPage = "searchResultsPage";
    public const string HideFromNavigation = "umbracoNaviHide";
    public const string NavigationTitle = "navigationTitle";

    // Article properties
    public const string ArticleBody = "bodyText";
    public const string ArticleDate = "publishDate";
    public const string ArticleAuthor = "author";
    public const string ArticleExcerpt = "excerpt";
    public const string ArticleImage = "image";

    // Home → its Site Settings node
    public const string SiteSettings = "siteSettings";

    // Site configuration (Site Settings / Global Defaults; on Home before 0.13)
    public const string SiteName = "siteName";
    public const string Logo = "logo";
    public const string LogoAlt = "logoAlt";
    public const string LogoInverse = "logoInverse";
    /// <summary>Optional browser tab icon (Site Settings › Company). Falls back to a generated SVG.</summary>
    public const string Favicon = "favicon";
    public const string Theme = "theme";
    public const string HeaderVariant = "headerVariant";
    public const string StickyHeader = "stickyHeader";
    public const string MainNavigation = "mainNavigation";
    public const string HeaderButtons = "headerButtons";
    public const string FooterVariant = "footerVariant";
    public const string FooterColumns = "footerColumns";
    public const string SocialLinks = "socialLinks";
    public const string Copyright = "copyright";

    /// <summary>0.105: "Designed &amp; developed by UMBFY" under the copyright (on unless turned off).</summary>
    public const string ShowSiteCredit = "showSiteCredit";
    public const string ShowBreadcrumbs = "showBreadcrumbs";
    /// <summary>SK-08.14: <c>after-header</c>, <c>in-banner</c>, <c>after-banner</c> or <c>before-footer</c>.</summary>
    public const string BreadcrumbPlacement = "breadcrumbPlacement";
    /// <summary>SK-08.14: <c>simple</c>, <c>pills</c> or <c>underline</c>.</summary>
    public const string BreadcrumbStyle = "breadcrumbStyle";
    /// <summary>0.105: look of the page title band — <c>plain</c>, <c>muted</c>, <c>brand</c>, <c>dark</c> or <c>centred</c>.</summary>
    public const string PageBannerStyle = "pageBannerStyle";
    /// <summary>SK-08.14: short notice shown on every page (common page chrome).</summary>
    public const string CommonNotice = "commonNotice";
    public const string NotFoundPage = "notFoundPage";
    public const string ContactEmail = "contactEmail";

    // Header (Site Settings › Header & Menu, and Header nodes)
    public const string Menu = "menu";
    public const string UtilityBar = "utilityBar";
    public const string UtilityMenu = "utilityMenu";
    public const string TransparentHeader = "transparentHeader";
    public const string HeaderDesign = "headerDesign";

    /// <summary>Styling and motion of a section or marketing component (on its settings element).</summary>
    public const string ComponentDesign = "componentDesign";

    /// <summary>Colour, gradient, image or video of a block's card; the Background is the band around it.</summary>
    public const string CardBackground = "cardBackground";

    // SK-08.12 shared design editors (settings elements)
    public const string HeadingStyle = "headingStyle";
    public const string TextStyle = "textStyle";
    public const string TitleStyle = "titleStyle";
    public const string GridLayout = "gridLayout";
    public const string CssClass = "cssClass";
    /// <summary>Hero Layout › Height: <c>small</c>, <c>medium</c>, <c>large</c>, or <c>viewport</c>.</summary>
    public const string HeroHeight = "heroHeight";

    // Footer (Site Settings › Footer, and Footer nodes)
    public const string FooterCtaHeading = "footerCtaHeading";
    public const string FooterCtaText = "footerCtaText";
    public const string FooterCtaButtons = "footerCtaButtons";
    public const string LegalLinks = "legalLinks";
    public const string ShowContact = "showContact";
    public const string ShowSocialLinks = "showSocialLinks";
    public const string FooterDesign = "footerDesign";
    public const string FooterNewsletter = "footerNewsletter";

    // Menu nodes and items
    public const string MenuItems = "menuItems";
    public const string MenuItemLabel = "label";
    public const string MenuItemLink = "link";
    public const string MenuItemDescription = "description";
    public const string MenuItemIcon = "icon";
    public const string MenuItemMega = "megaMenu";

    // 0.95: bottom dock entries (Menu Item and Menu Link).
    public const string MenuItemShowInDock = "showInDock";
    public const string MenuItemDockLabel = "dockLabel";

    // SK-08.4.4: menu design and mega menu options.
    public const string MenuDesign = "menuDesign";
    public const string MenuItemHeading = "isHeading";
    public const string MegaColumns = "megaColumns";
    public const string MegaWidth = "megaWidth";
    public const string FeaturedTitle = "featuredTitle";
    public const string FeaturedText = "featuredText";
    public const string FeaturedImage = "featuredImage";
    public const string FeaturedLink = "featuredLink";
    public const string MenuItemChildren = "children";

    // Page layout overrides (Page / Article; inherited by sub pages)
    public const string PageHeader = "pageHeader";

    /// <summary>
    /// The website's header: a Header node (Navigation) used on every page instead of the header fields on the
    /// settings themselves (SK-08.8). A page's own Header still wins.
    /// </summary>
    public const string WebsiteHeader = "websiteHeader";

    /// <summary>The website's footer: a Footer node used on every page (SK-08.8). A page's own Footer still wins.</summary>
    public const string WebsiteFooter = "websiteFooter";
    public const string PageFooter = "pageFooter";

    /// <summary>Width and chrome of one page (Layout tab; Home has it too). Not inherited.</summary>
    public const string PageLayout = "pageLayout";

    /// <summary>Per-page switch for the title banner shown when the page does not open with a Hero.</summary>
    public const string PageBanner = "showPageBanner";

    /// <summary>Per-page switch for the breadcrumb trail. Independent of the site-wide one, which still wins when off.</summary>
    public const string PageBreadcrumbs = "showPageBreadcrumbs";

    // Themes (SK-08.3): Theme nodes, the site's theme and per-page overrides
    public const string ThemeDesign = "design";

    /// <summary>THEME-R05: the theme's Section Style collection (a Block List of section style elements).</summary>
    public const string ThemeSectionStyles = "themeSectionStyles";

    /// <summary>Element type of one section style, and the aliases of its fields.</summary>
    public const string ThemeSectionStyle = "umbfyThemeSectionStyle";

    public const string SectionStyleName = "styleName";
    public const string SectionStyleScheme = "styleScheme";
    public const string SectionStylePadding = "stylePadding";
    public const string SectionStyleBorder = "styleBorder";
    public const string SectionStyleRadius = "styleRadius";
    public const string SectionStyleShadow = "styleShadow";
    public const string SectionStyleAlign = "styleAlign";

    /// <summary>
    /// THEME-R05: a section style can paint a gradient instead of a flat scheme. The recipe has carried these
    /// three since schema 3; the native collection gained them in v38 so a stored style survives a native save
    /// and the migration into the collection loses nothing (V1 issue #432).
    /// </summary>
    public const string SectionStyleGradientFrom = "styleGradientFrom";

    /// <inheritdoc cref="SectionStyleGradientFrom" />
    public const string SectionStyleGradientTo = "styleGradientTo";

    /// <inheritdoc cref="SectionStyleGradientFrom" />
    public const string SectionStyleGradientAngle = "styleGradientAngle";
    /// <summary>0.105: the gradient's shape, linear (empty), radial or conic ("Angular").</summary>
    public const string SectionStyleGradientType = "styleGradientType";

    /// <summary>
    /// THEME-R05: the permanent Base Content Section, edited as native fields on the Sections tab rather than as
    /// an entry in the collection, so it cannot be deleted, renamed or reordered. Every named style inherits from
    /// it directly: a field the style leaves empty takes the base's value (V1 issue #433).
    /// </summary>
    public const string SectionBaseScheme = "sectionBaseScheme";

    /// <inheritdoc cref="SectionBaseScheme" />
    public const string SectionBaseGradientFrom = "sectionBaseGradientFrom";

    /// <inheritdoc cref="SectionBaseScheme" />
    public const string SectionBaseGradientTo = "sectionBaseGradientTo";

    /// <inheritdoc cref="SectionBaseScheme" />
    public const string SectionBaseGradientAngle = "sectionBaseGradientAngle";
    /// <inheritdoc cref="SectionStyleGradientType" />
    public const string SectionBaseGradientType = "sectionBaseGradientType";

    /// <inheritdoc cref="SectionBaseScheme" />
    public const string SectionBasePadding = "sectionBasePadding";

    /// <inheritdoc cref="SectionBaseScheme" />
    public const string SectionBaseBorder = "sectionBaseBorder";

    /// <inheritdoc cref="SectionBaseScheme" />
    public const string SectionBaseRadius = "sectionBaseRadius";

    /// <inheritdoc cref="SectionBaseScheme" />
    public const string SectionBaseShadow = "sectionBaseShadow";

    /// <inheritdoc cref="SectionBaseScheme" />
    public const string SectionBaseAlign = "sectionBaseAlign";

    /// <summary>
    /// V1 issue #433: a section style's own ink — the colours of the text roles inside the band. Each is a theme
    /// colour token, a colour scheme id or a hex colour; empty inherits the Base Content Section and then the
    /// band's colour scheme.
    /// </summary>
    public const string SectionStyleHeadingColor = "styleHeadingColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionStyleTextColor = "styleTextColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionStyleMutedColor = "styleMutedColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionStyleEyebrowColor = "styleEyebrowColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionStyleLinkColor = "styleLinkColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionStyleLinkHoverColor = "styleLinkHoverColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionStyleMarkerColor = "styleMarkerColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionStyleBorderColor = "styleBorderColor";

    public const string SectionStyleHighlightColor = "styleHighlightColor";

    public const string SectionStyleHighlightTextColor = "styleHighlightTextColor";

    /// <summary>
    /// V1 issue #433: how a section style lays out what sits inside the band — the vertical rhythm between a
    /// heading, its text and its buttons, where the eyebrow sits, and whether the eyebrow carries a rule.
    /// </summary>
    public const string SectionStyleGap = "styleGap";

    /// <inheritdoc cref="SectionStyleGap" />
    public const string SectionStyleEyebrowPosition = "styleEyebrowPosition";

    /// <inheritdoc cref="SectionStyleGap" />
    public const string SectionStyleEyebrowLine = "styleEyebrowLine";

    /// <summary>
    /// V1 issue #433: the button style the band's own buttons use. A button that already carries a named style
    /// keeps it; this restyles the ones that do not, the way a colour scheme already restyles them.
    /// </summary>
    public const string SectionStyleButtons = "styleButtons";

    /// <inheritdoc cref="SectionStyleButtons" />
    public const string SectionBaseButtons = "sectionBaseButtons";

    /// <summary>
    /// V1 issue #433: what the style changes on a small screen. Empty means the band looks on mobile the way it
    /// looks everywhere else, which is what every style did before.
    /// </summary>
    public const string SectionStyleMobilePadding = "styleMobilePadding";

    /// <inheritdoc cref="SectionStyleMobilePadding" />
    public const string SectionStyleMobileAlign = "styleMobileAlign";

    /// <inheritdoc cref="SectionStyleMobilePadding" />
    public const string SectionBaseMobilePadding = "sectionBaseMobilePadding";

    /// <inheritdoc cref="SectionStyleMobilePadding" />
    public const string SectionBaseMobileAlign = "sectionBaseMobileAlign";

    /// <inheritdoc cref="SectionStyleGap" />
    public const string SectionBaseGap = "sectionBaseGap";

    /// <inheritdoc cref="SectionStyleGap" />
    public const string SectionBaseEyebrowPosition = "sectionBaseEyebrowPosition";

    /// <inheritdoc cref="SectionStyleGap" />
    public const string SectionBaseEyebrowLine = "sectionBaseEyebrowLine";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionBaseHeadingColor = "sectionBaseHeadingColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionBaseTextColor = "sectionBaseTextColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionBaseMutedColor = "sectionBaseMutedColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionBaseEyebrowColor = "sectionBaseEyebrowColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionBaseLinkColor = "sectionBaseLinkColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionBaseLinkHoverColor = "sectionBaseLinkHoverColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionBaseMarkerColor = "sectionBaseMarkerColor";

    /// <inheritdoc cref="SectionStyleHeadingColor" />
    public const string SectionBaseBorderColor = "sectionBaseBorderColor";

    /// <summary>
    /// THEME-R04: the permanent Base Button, the style every named button style inherits from. Like the Base
    /// Content Section it is native fields on the Buttons tab rather than an entry in the collection, so it
    /// cannot be deleted, renamed or reordered (V1 issue #433).
    /// </summary>
    public const string ButtonBaseBase = "buttonBaseBase";

    /// <inheritdoc cref="ButtonBaseBase" />
    public const string ButtonBaseScheme = "buttonBaseScheme";

    /// <inheritdoc cref="ButtonBaseBase" />
    public const string ButtonBaseShape = "buttonBaseShape";

    /// <inheritdoc cref="ButtonBaseBase" />
    public const string ButtonBaseSize = "buttonBaseSize";

    /// <inheritdoc cref="ButtonBaseBase" />
    public const string ButtonBaseCase = "buttonBaseCase";

    /// <inheritdoc cref="ButtonBaseBase" />
    public const string ButtonBaseWeight = "buttonBaseWeight";

    /// <summary>
    /// V1 issue #433: a button style's own colours and border width, overriding what its kind and colour scheme
    /// derive. Empty inherits the Base Button, then the derived colour.
    /// </summary>
    public const string ButtonStyleTextColor = "buttonTextColor";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonStyleBackgroundColor = "buttonBackgroundColor";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonStyleBorderColor = "buttonBorderColor";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonStyleHoverTextColor = "buttonHoverTextColor";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonStyleHoverBackgroundColor = "buttonHoverBackgroundColor";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonStyleHoverBorderColor = "buttonHoverBorderColor";

    /// <summary>How a button of this style answers the mouse and the keyboard: a motion, not a colour.</summary>
    public const string ButtonStyleHoverEffect = "buttonHoverEffect";

    public const string ButtonStyleGradientFrom = "buttonGradientFrom";

    public const string ButtonStyleGradientTo = "buttonGradientTo";

    public const string ButtonStyleGradientAngle = "buttonGradientAngle";

    public const string ButtonStyleHoverGradientFrom = "buttonHoverGradientFrom";

    public const string ButtonStyleHoverGradientTo = "buttonHoverGradientTo";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonStyleBorderWidth = "buttonBorderWidth";

    /// <summary>
    /// V1 issue #433: a button style's own typography and icon metrics. Empty inherits the Base Button, then
    /// the theme's own button settings.
    /// </summary>
    public const string ButtonStyleFont = "buttonFont";

    /// <inheritdoc cref="ButtonStyleFont" />
    public const string ButtonStyleLetterSpacing = "buttonLetterSpacing";

    /// <inheritdoc cref="ButtonStyleFont" />
    public const string ButtonStyleIconSize = "buttonIconSize";

    /// <inheritdoc cref="ButtonStyleFont" />
    public const string ButtonStyleIconGap = "buttonIconGap";

    /// <summary>
    /// V1 issue #433: what the button style changes on a small screen. Empty means it looks on mobile the way it
    /// looks everywhere else, which is what every style did before.
    /// </summary>
    public const string ButtonStyleMobileSize = "buttonMobileSize";

    /// <inheritdoc cref="ButtonStyleMobileSize" />
    public const string ButtonStyleMobileWidth = "buttonMobileWidth";

    /// <inheritdoc cref="ButtonStyleMobileSize" />
    public const string ButtonBaseMobileSize = "buttonBaseMobileSize";

    /// <inheritdoc cref="ButtonStyleMobileSize" />
    public const string ButtonBaseMobileWidth = "buttonBaseMobileWidth";

    /// <inheritdoc cref="ButtonStyleFont" />
    public const string ButtonBaseFont = "buttonBaseFont";

    /// <inheritdoc cref="ButtonStyleFont" />
    public const string ButtonBaseLetterSpacing = "buttonBaseLetterSpacing";

    /// <inheritdoc cref="ButtonStyleFont" />
    public const string ButtonBaseIconSize = "buttonBaseIconSize";

    /// <inheritdoc cref="ButtonStyleFont" />
    public const string ButtonBaseIconGap = "buttonBaseIconGap";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonBaseTextColor = "buttonBaseTextColor";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonBaseBackgroundColor = "buttonBaseBackgroundColor";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonBaseBorderColor = "buttonBaseBorderColor";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonBaseHoverTextColor = "buttonBaseHoverTextColor";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonBaseHoverBackgroundColor = "buttonBaseHoverBackgroundColor";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonBaseHoverBorderColor = "buttonBaseHoverBorderColor";

    /// <inheritdoc cref="ButtonStyleTextColor" />
    public const string ButtonBaseBorderWidth = "buttonBaseBorderWidth";

    /// <summary>
    /// V1 issue #434: the theme's Font Library (a Block List of font elements). Each entry is one family in one
    /// style and weight, from the system stack, Google Fonts or the site's own files; typography roles then
    /// choose from the library rather than naming a family of their own.
    /// </summary>
    public const string ThemeFonts = "themeFontLibrary";

    /// <summary>
    /// V1 issue #434: the theme's typography (a Block List of role elements). One row per role the site
    /// stylesheet reads, each overriding only the fields it fills in.
    /// </summary>
    public const string ThemeTypography = "themeTypography";

    /// <summary>Element type of one typography role, and the aliases of its fields.</summary>
    public const string ThemeTypographyRole = "umbfyThemeTypography";

    public const string TypeRoleName = "typeRole";
    public const string TypeRoleFont = "typeRoleFont";
    public const string TypeRoleLineHeight = "typeRoleLineHeight";
    public const string TypeRoleLetterSpacing = "typeRoleLetterSpacing";
    public const string TypeRoleTransform = "typeRoleTransform";
    public const string TypeRoleWeight = "typeRoleWeight";
    public const string TypeRoleColor = "typeRoleColor";
    public const string TypeRoleSizeMobile = "typeRoleSizeMobile";
    public const string TypeRoleSizeTablet = "typeRoleSizeTablet";
    public const string TypeRoleSizeDesktop = "typeRoleSizeDesktop";
    public const string TypeRoleSizeWide = "typeRoleSizeWide";

    /// <summary>Element type of one font in the library, and the aliases of its fields.</summary>
    public const string ThemeFont = "umbfyThemeFont";

    public const string FontEntryName = "fontEntryName";
    public const string FontEntrySource = "fontEntrySource";
    public const string FontEntryFamily = "fontEntryFamily";
    public const string FontEntryStyle = "fontEntryStyle";
    public const string FontEntryWeight = "fontEntryWeight";
    public const string FontEntryCustomName = "fontEntryCustomName";
    public const string FontEntryCustomStack = "fontEntryCustomStack";
    public const string FontEntryCustomFiles = "fontEntryCustomFiles";

    /// <summary>THEME-R05: the theme's Button Style collection (a Block List of button style elements).</summary>
    public const string ThemeButtonStyles = "themeButtonStyles";

    /// <summary>Element type of one button style, and the aliases of its fields.</summary>
    public const string ThemeButtonStyle = "umbfyThemeButtonStyle";

    public const string ButtonStyleName = "buttonName";
    public const string ButtonStyleBase = "buttonBase";
    public const string ButtonStyleScheme = "buttonScheme";
    public const string ButtonStyleShape = "buttonShape";
    public const string ButtonStyleSize = "buttonSize";
    public const string ButtonStyleCase = "buttonCase";
    public const string ButtonStyleWeight = "buttonWeight";
    public const string SiteTheme = "siteTheme";
    public const string PageTheme = "pageTheme";

    // Contact details (Site Settings)
    public const string PublicEmail = "publicEmail";
    public const string Phone = "phone";
    public const string Address = "address";
    public const string OpeningHours = "openingHours";

    // Domains (Site Settings)
    public const string PrimaryDomain = "primaryDomain";
    public const string RedirectToPrimaryDomain = "redirectToPrimaryDomain";
    public const string StagingDomains = "stagingDomains";

    // Privacy & analytics (Home)
    public const string CookieBanner = "cookieBanner";
    public const string CookieBannerText = "cookieBannerText";
    public const string CookiePolicyLink = "cookiePolicyLink";
    public const string AnalyticsProvider = "analyticsProvider";
    public const string AnalyticsId = "analyticsId";
    public const string AnalyticsHost = "analyticsHost";

    // Marketing (Site Settings / Global Defaults › Marketing; the newsletter target also on the block)
    public const string NewsletterTarget = "newsletter";
    public const string MetaPixelId = "metaPixelId";
    public const string LinkedInPartnerId = "linkedInPartnerId";
    public const string TikTokPixelId = "tikTokPixelId";
    public const string GoogleAdsId = "googleAdsId";
    public const string ClarityProjectId = "clarityProjectId";
    public const string HotjarSiteId = "hotjarSiteId";

    /// <summary>Contact form: optional "also send me the newsletter" checkbox text.</summary>
    public const string ContactNewsletterOptIn = "newsletterOptIn";

    /// <summary>0.90: Contact Form / Newsletter Signup page visitors go to after sending (conversion tracking).</summary>
    public const string ThankYouPage = "thankYouPage";

    // Universal block settings (added to every component settings element)
    public const string AnchorId = "anchorId";
    public const string HideBlock = "hideBlock";

    // Document / element type keys (0008 range)
    public static readonly Guid HomeDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000001");
    public static readonly Guid PageDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000002");
    public static readonly Guid SeoCompositionKey = Guid.Parse("a1000001-0008-4000-8000-000000000003");
    public static readonly Guid NavigationCompositionKey = Guid.Parse("a1000001-0008-4000-8000-000000000004");
    public static readonly Guid ArticleDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000005");
    public static readonly Guid SectionBlockKey = Guid.Parse("a1000001-0008-4000-8000-000000000010");
    public static readonly Guid SectionBlockSettingsKey = Guid.Parse("a1000001-0008-4000-8000-000000000011");
    public static readonly Guid TwoColumnsBlockKey = Guid.Parse("a1000001-0008-4000-8000-000000000012");
    public static readonly Guid TwoColumnsSettingsKey = Guid.Parse("a1000001-0008-4000-8000-000000000013");
    public static readonly Guid ThreeColumnsBlockKey = Guid.Parse("a1000001-0008-4000-8000-000000000014");
    public static readonly Guid ThreeColumnsSettingsKey = Guid.Parse("a1000001-0008-4000-8000-000000000015");
    public static readonly Guid ImageBlockKey = Guid.Parse("a1000001-0008-4000-8000-000000000016");
    public static readonly Guid ImageBlockSettingsKey = Guid.Parse("a1000001-0008-4000-8000-000000000017");
    public static readonly Guid SpacerBlockKey = Guid.Parse("a1000001-0008-4000-8000-000000000018");
    public static readonly Guid FooterColumnItemKey = Guid.Parse("a1000001-0008-4000-8000-000000000019");
    public static readonly Guid ContactFormBlockKey = Guid.Parse("a1000001-0008-4000-8000-000000000020");
    public static readonly Guid ContactFormSettingsKey = Guid.Parse("a1000001-0008-4000-8000-000000000021");
    public static readonly Guid NewsletterBlockKey = Guid.Parse("a1000001-0008-4000-8000-000000000022");
    public static readonly Guid NewsletterSettingsKey = Guid.Parse("a1000001-0008-4000-8000-000000000023");

    /// <summary>0.80: Block List of one Contact Form or Newsletter Signup, shown by Hero › Split with Form.</summary>
    public static readonly Guid HeroFormDataTypeKey = Guid.Parse("a1000001-0008-4000-8000-0000000000bd");

    /// <summary>Block List of Hero blocks: the slides of a Hero Slider.</summary>
    public static readonly Guid HeroSlidesDataTypeKey = Guid.Parse("a1000001-0008-4000-8000-0000000000e1");
    public static readonly Guid HeroSliderAutoplayDataTypeKey = Guid.Parse("a1000001-0008-4000-8000-0000000000e2");
    public static readonly Guid HeroSliderControlsDataTypeKey = Guid.Parse("a1000001-0008-4000-8000-0000000000e3");
    public static readonly Guid SearchResultsBlockKey = Guid.Parse("a1000001-0008-4000-8000-000000000024");
    public static readonly Guid SearchResultsSettingsKey = Guid.Parse("a1000001-0008-4000-8000-000000000025");
    public static readonly Guid SettingsRootDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000030");
    public static readonly Guid SiteSettingsDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000031");
    public static readonly Guid GlobalSettingsDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000032");
    public static readonly Guid SiteConfigurationCompositionKey = Guid.Parse("a1000001-0008-4000-8000-000000000033");
    public static readonly Guid MenuDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000034");
    public static readonly Guid HeaderDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000035");
    public static readonly Guid FooterDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000036");
    public static readonly Guid MenuItemElementKey = Guid.Parse("a1000001-0008-4000-8000-000000000037");
    public static readonly Guid MenuSubItemElementKey = Guid.Parse("a1000001-0008-4000-8000-000000000038");
    public static readonly Guid LayoutCompositionKey = Guid.Parse("a1000001-0008-4000-8000-000000000039");
    public static readonly Guid ThemeDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000040");
    public static readonly Guid NavigationFolderDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000041");
    public static readonly Guid DesignsFolderDocumentTypeKey = Guid.Parse("a1000001-0008-4000-8000-000000000042");

    // Content created by the package (stable so every environment has the same nodes)
    public static readonly Guid SettingsRootContentKey = Guid.Parse("a1000001-0c0c-4000-8000-000000000001");
    public static readonly Guid GlobalDefaultsContentKey = Guid.Parse("a1000001-0c0c-4000-8000-000000000002");

    // Block Grid area keys (stable so existing content keeps its area assignment)
    public static readonly Guid SectionAreaKey = Guid.Parse("a1000001-0008-4000-8000-0000000000a1");
    public static readonly Guid TwoColumnsLeftAreaKey = Guid.Parse("a1000001-0008-4000-8000-0000000000a2");
    public static readonly Guid TwoColumnsRightAreaKey = Guid.Parse("a1000001-0008-4000-8000-0000000000a3");
    public static readonly Guid ThreeColumnsFirstAreaKey = Guid.Parse("a1000001-0008-4000-8000-0000000000a4");
    public static readonly Guid ThreeColumnsSecondAreaKey = Guid.Parse("a1000001-0008-4000-8000-0000000000a5");
    public static readonly Guid ThreeColumnsThirdAreaKey = Guid.Parse("a1000001-0008-4000-8000-0000000000a6");

    // Block Grid group keys
    public static readonly Guid GroupLayoutKey = Guid.Parse("a1000001-0008-4000-8000-0000000000b1");
    public static readonly Guid GroupHeroKey = Guid.Parse("a1000001-0008-4000-8000-0000000000b2");
    public static readonly Guid GroupContentKey = Guid.Parse("a1000001-0008-4000-8000-0000000000b3");
    public static readonly Guid GroupFeaturesKey = Guid.Parse("a1000001-0008-4000-8000-0000000000b4");
    public static readonly Guid GroupSocialProofKey = Guid.Parse("a1000001-0008-4000-8000-0000000000b5");
    public static readonly Guid GroupConversionKey = Guid.Parse("a1000001-0008-4000-8000-0000000000b6");
    public static readonly Guid GroupMediaKey = Guid.Parse("a1000001-0008-4000-8000-0000000000b7");

    // Data type keys (5555 range)
    public static readonly Guid ColumnRatioDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000001");
    public static readonly Guid VerticalAlignDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000002");
    public static readonly Guid SpacerSizeDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000003");
    public static readonly Guid AspectRatioDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000004");
    public static readonly Guid FooterColumnsDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000005");
    public static readonly Guid IconPickerDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000006");
    public static readonly Guid VisibilityDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000007");
    public static readonly Guid MetaDescriptionDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000008");
    public static readonly Guid DateDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000009");
    public static readonly Guid ContactFormStyleDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000000a");
    public static readonly Guid AnalyticsProviderDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000000b");
    public static readonly Guid SiteSettingsPickerDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000000c");
    public static readonly Guid ToggleOnDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000000d");

    /// <summary>
    /// V1 issue #435: the switch for a block intro, drawn by the Default-On Toggle so that a block saved before
    /// the switch existed shows as on, which is how the renderer reads an empty value.
    /// </summary>
    public static readonly Guid ShowIntroToggleDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000052");
    public static readonly Guid MenuPickerDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000000e");
    public static readonly Guid HeaderPickerDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000000f");
    public static readonly Guid FooterPickerDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000010");
    public static readonly Guid MenuItemsDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000011");
    public static readonly Guid MenuSubItemsDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000012");
    public static readonly Guid ThemePickerDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000013");
    public static readonly Guid ThemeDesignerDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000014");

    /// <summary>
    /// ADR-0020: the preset picker on the theme's General tab. Picking a preset fills in the native tabs, so
    /// the properties stay the one owner of every value; it stores the preset id in <c>basedOn</c>.
    /// </summary>
    public static readonly Guid ThemePresetDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000050");

    /// <summary>
    /// ADR-0020: the read-only editor the derived <c>design</c> snapshot uses, so a theme has no second
    /// editable copy of its design. The Theme Designer data type above stays installed for rollback.
    /// </summary>
    public static readonly Guid ThemeDesignSnapshotDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000049");

    public static readonly Guid ThemeSectionStyleKey = Guid.Parse("a1000001-0008-4000-8000-0000000000c0");
    public static readonly Guid ThemeSectionStylesDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000048");

    public static readonly Guid ThemeTypographyRoleKey = Guid.Parse("a1000001-0008-4000-8000-0000000000c3");
    public static readonly Guid ThemeTypographyDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000097");

    public static readonly Guid ThemeFontKey = Guid.Parse("a1000001-0008-4000-8000-0000000000c2");
    public static readonly Guid ThemeFontsDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000096");

    public static readonly Guid ThemeButtonStyleKey = Guid.Parse("a1000001-0008-4000-8000-0000000000c1");
    public static readonly Guid ThemeButtonStylesDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000051");
    public static readonly Guid NewsletterTargetDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000015");
    public static readonly Guid HeaderDesignDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000018");
    public static readonly Guid MenuDesignDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000019");
    public static readonly Guid MegaColumnsDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000001a");
    public static readonly Guid MegaWidthDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000001b");
    public static readonly Guid FooterDesignDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000001c");
    public static readonly Guid FooterNewsletterDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000001d");
    // SK-08.12 shared design editors
    public const string CardItemSettings = "umbfyCardItemSettings";
    public static readonly Guid CardItemSettingsKey = Guid.Parse("a1000001-0008-4000-8000-0000000000b8");
    // SK-08.13 item-level design
    public const string FeatureItemSettings = "umbfyFeatureItemSettings";
    public static readonly Guid FeatureItemSettingsKey = Guid.Parse("a1000001-0008-4000-8000-0000000000b9");
    public const string StatisticItemSettings = "umbfyStatisticItemSettings";
    public static readonly Guid StatisticItemSettingsKey = Guid.Parse("a1000001-0008-4000-8000-0000000000ba");
    public const string TestimonialItemSettings = "umbfyTestimonialItemSettings";
    public static readonly Guid TestimonialItemSettingsKey = Guid.Parse("a1000001-0008-4000-8000-0000000000bb");
    public const string PricingPlanSettings = "umbfyPricingPlanSettings";
    public static readonly Guid PricingPlanSettingsKey = Guid.Parse("a1000001-0008-4000-8000-0000000000bc");
    public static readonly Guid HeadingStyleDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000020");
    public static readonly Guid TextStyleDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000021");
    public static readonly Guid TitleStyleDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000022");
    public static readonly Guid CardTypeDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000023");
    public static readonly Guid CardImagePositionDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000024");
    public static readonly Guid CardColumnSpanDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000025");
    public static readonly Guid CardRowSpanDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000026");
    public static readonly Guid GridLayoutDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000027");

    // SK-08.12.6 component field refinements (same storage as the fields they replace).
    public static readonly Guid VideoRatioDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000028");
    public static readonly Guid SocialPlatformDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000029");
    public static readonly Guid CurrencyDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000002a");
    public static readonly Guid GridColumnsDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000002b");
    public static readonly Guid GradientAngleDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000098");

    /// <summary>"UMBFY - Colour Palette": the Colours tab's ready palettes (stores the id last applied).</summary>
    public static readonly Guid ColourPaletteDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000099");

    /// <summary>
    /// "UMBFY - Colour Palettes" (0.105): the same editor over text storage, so the field can also keep the theme's
    /// own palettes. The 0.105 field was Plain.String over Nvarchar, which holds 512 characters.
    /// </summary>
    public static readonly Guid ColourPaletteLibraryDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000009a");

    /// <summary>0.105: the Fonts tab's ready heading + body pairings (stores the id of the set last applied).</summary>
    public static readonly Guid FontSetDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000009e");

    /// <summary>0.105: the Sections tab's style library (cards and a sidebar over the section fields).</summary>
    public static readonly Guid SectionStyleLibraryDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000009b");

    /// <summary>0.105: the Buttons tab's style library.</summary>
    public static readonly Guid ButtonStyleLibraryDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000009c");

    /// <summary>0.105: the Headings tab's style library (per-role heading and text styles).</summary>
    public static readonly Guid HeadingStyleLibraryDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000009d");
    public static readonly Guid RatingDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000002c");
    public static readonly Guid ItemCountDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000002d");
    public static readonly Guid PageSizeDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000002e");
    public static readonly Guid TabNumberDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000002f");
    public static readonly Guid CountdownDateDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000032");

    /// <summary>0.76: Component Design limited to one card or item (look, corners, shadow, border, padding, hover).</summary>
    public static readonly Guid ItemDesignDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000033");

    // 0.89 Logo Cloud: logo colour and size, picked from drawings (Visual Choice on DropDown.Flexible).
    public static readonly Guid LogoColourDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000034");
    public static readonly Guid LogoSizeDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000035");

    // 0.91 Team / Page Listing: photo shape (Visual Choice), member social links, hand-picked pages, sort order.
    public static readonly Guid PhotoShapeDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000036");
    public static readonly Guid SocialLinksDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000037");
    public static readonly Guid ListingPagesDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000038");
    public static readonly Guid ListingSortDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000039");

    // 0.92 Video Embed: the Media Source editor limited to a video file, YouTube or Vimeo (the block has its own poster).
    public static readonly Guid VideoSourceDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000003a");

    // 0.93 Icon List / Countdown: icon style (Visual Choice), timer units and what happens when it ends.
    public static readonly Guid IconStyleDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000003b");
    public static readonly Guid CountdownUnitsDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000003c");
    public static readonly Guid CountdownEndDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000003d");

    // 0.96 Map & Location: provider, zoom, height and loading (Visual Choice).
    public static readonly Guid MapProviderDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000003e");
    public static readonly Guid MapZoomDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000003f");
    public static readonly Guid MapHeightDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000040");
    public static readonly Guid MapLoadDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000041");

    // 0.97 Safe Embed (frame size, loading) and Code Block (language).
    public static readonly Guid EmbedSizeDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000042");
    public static readonly Guid EmbedLoadDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000043");
    public static readonly Guid CodeLanguageDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000044");
    public static readonly Guid HtmlEmbedSizeDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000045");
    public static readonly Guid StructuredDataTypeDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000046");
    public static readonly Guid SiteMapDepthDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000047");

    public static readonly Guid CardBackgroundDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000054");
    public static readonly Guid ComponentDesignDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000001e");
    public static readonly Guid PageLayoutDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-00000000001f");
    public static readonly Guid BreadcrumbPlacementDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000030");
    public static readonly Guid BreadcrumbStyleDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000031");
    public static readonly Guid PageBannerStyleDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000053");
    public static readonly Guid NewsletterStyleDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000016");
    public static readonly Guid NewsletterNameFieldsDataTypeKey = Guid.Parse("a1000001-5555-4000-8000-000000000017");

    /// <summary>Dropdown labels for <see cref="BreadcrumbPlacement"/> (stored values).</summary>
    public static IReadOnlyList<string> BreadcrumbPlacementLabels { get; } =
    [
        "After header",
        "In banner (over hero)",
        "After banner",
        "Before footer",
    ];

    /// <summary>Dropdown labels for <see cref="BreadcrumbStyle"/>.</summary>
    public static IReadOnlyList<string> BreadcrumbStyleLabels { get; } =
    [
        "Simple",
        "Pills",
        "Underline",
        "Buttons",
        "Floating card",
    ];

    /// <summary>Dropdown labels for <see cref="Site.PageBannerStyle"/>.</summary>
    public static IReadOnlyList<string> PageBannerStyleLabels { get; } =
    [
        "Plain",
        "Muted band",
        "Brand band",
        "Dark band",
        "Centred with a rule",
    ];

    /// <summary>
    /// Properties that belong to a site's configuration. They live on Site Settings / Global Defaults
    /// (through <see cref="SiteConfigurationComposition"/>) and were on Home before 0.13.
    /// </summary>
    public static IReadOnlyList<string> SiteConfigurationProperties { get; } =
    [
        SiteName, Logo, LogoAlt, LogoInverse, Favicon, SiteTheme, Theme, ShowBreadcrumbs, BreadcrumbPlacement, BreadcrumbStyle, PageBannerStyle, CommonNotice, NotFoundPage, ContactEmail,
        SearchResultsPage, StructuredDataEnabled, ShowSiteCredit,
        PublicEmail, Phone, Address, OpeningHours,
        PrimaryDomain, RedirectToPrimaryDomain, StagingDomains,
        WebsiteHeader, HeaderVariant, StickyHeader, MainNavigation, HeaderButtons, Menu, UtilityBar, UtilityMenu, TransparentHeader, HeaderDesign, MenuDesign, Header.HeaderBuilderAliases.HeaderLayoutPreview, Header.HeaderBuilderAliases.HeaderLayout,
        WebsiteFooter, FooterVariant, FooterColumns, SocialLinks, Copyright,
        FooterCtaHeading, FooterCtaText, FooterCtaButtons, LegalLinks, ShowContact, ShowSocialLinks, FooterDesign, FooterNewsletter, Footers.FooterBuilderAliases.FooterLayoutPreview, Footers.FooterBuilderAliases.FooterLayout,
        AnalyticsProvider, AnalyticsId, AnalyticsHost, CookieBanner, CookieBannerText, CookiePolicyLink,
        NewsletterTarget, MetaPixelId, LinkedInPartnerId, TikTokPixelId, GoogleAdsId, ClarityProjectId, HotjarSiteId,
    ];

    /// <summary>Properties of a Header node (the same aliases as the site's default header).</summary>
    public static IReadOnlyList<string> HeaderProperties { get; } =
        [HeaderVariant, StickyHeader, TransparentHeader, Menu, HeaderButtons, UtilityBar, UtilityMenu, HeaderDesign, Header.HeaderBuilderAliases.HeaderLayoutPreview, Header.HeaderBuilderAliases.HeaderLayout];

    /// <summary>Properties of a Menu node.</summary>
    public static IReadOnlyList<string> MenuProperties { get; } = [MenuItems, MenuDesign];

    /// <summary>Properties of a Footer node (the same aliases as the site's default footer).</summary>
    public static IReadOnlyList<string> FooterProperties { get; } =
        [FooterVariant, FooterCtaHeading, FooterCtaText, FooterCtaButtons, FooterColumns, LegalLinks, ShowContact, ShowSocialLinks, Copyright, FooterDesign, FooterNewsletter, Footers.FooterBuilderAliases.FooterLayoutPreview, Footers.FooterBuilderAliases.FooterLayout];

    /// <summary>The configuration properties that existed on Home before 0.13 (moved by the upgrade).</summary>
    public static IReadOnlyList<string> LegacyHomeProperties { get; } =
    [
        SiteName, Logo, LogoAlt, Theme, ShowBreadcrumbs, NotFoundPage, ContactEmail,
        HeaderVariant, StickyHeader, MainNavigation, HeaderButtons,
        FooterVariant, FooterColumns, SocialLinks, Copyright,
        AnalyticsProvider, AnalyticsId, AnalyticsHost, CookieBanner, CookieBannerText, CookiePolicyLink,
    ];

    /// <summary>
    /// Per-component variant picker data types are keyed deterministically from the component id
    /// so every component gets exactly the variants it supports.
    /// </summary>
    public static Guid VariantDataTypeKey(string componentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(componentId);
        byte[] hash = System.Security.Cryptography.MD5.HashData(
            System.Text.Encoding.UTF8.GetBytes("umbfy.variant-datatype:" + componentId));
        // Force RFC 4122 version 3 (name-based) bits for a well-formed GUID.
        hash[6] = (byte)((hash[6] & 0x0F) | 0x30);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash);
    }
}
