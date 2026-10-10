namespace UMBFY.Umbraco.StarterKit.SiteBuilder;

/// <summary>
/// Stable aliases and keys for the Site Builder layer: page Document Types, compositions,
/// layout blocks, and the per-component variant Data Types.
/// Keys are fixed so installs are idempotent across environments.
/// </summary>
public static class SiteBuilderAliases
{
    public const string SchemaVersion = "starter-kit-site-builder-v3";

    // Document types
    public const string HomeDocumentType = "umbfyHome";
    public const string PageDocumentType = "umbfyPage";
    public const string SeoComposition = "umbfySeoComposition";
    public const string NavigationComposition = "umbfyNavigationComposition";
    public const string ArticleDocumentType = "umbfyArticle";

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
    public const string HideFromNavigation = "umbracoNaviHide";
    public const string NavigationTitle = "navigationTitle";

    // Article properties
    public const string ArticleBody = "bodyText";
    public const string ArticleDate = "publishDate";
    public const string ArticleAuthor = "author";
    public const string ArticleExcerpt = "excerpt";
    public const string ArticleImage = "image";

    // Site root (Home) properties
    public const string SiteName = "siteName";
    public const string Logo = "logo";
    public const string LogoAlt = "logoAlt";
    public const string Theme = "theme";
    public const string HeaderVariant = "headerVariant";
    public const string StickyHeader = "stickyHeader";
    public const string MainNavigation = "mainNavigation";
    public const string HeaderButtons = "headerButtons";
    public const string FooterVariant = "footerVariant";
    public const string FooterColumns = "footerColumns";
    public const string SocialLinks = "socialLinks";
    public const string Copyright = "copyright";
    public const string ShowBreadcrumbs = "showBreadcrumbs";
    public const string NotFoundPage = "notFoundPage";
    public const string ContactEmail = "contactEmail";

    // Privacy & analytics (Home)
    public const string CookieBanner = "cookieBanner";
    public const string CookieBannerText = "cookieBannerText";
    public const string CookiePolicyLink = "cookiePolicyLink";
    public const string AnalyticsProvider = "analyticsProvider";
    public const string AnalyticsId = "analyticsId";
    public const string AnalyticsHost = "analyticsHost";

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
