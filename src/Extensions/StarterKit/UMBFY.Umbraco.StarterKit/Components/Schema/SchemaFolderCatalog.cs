namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Stable Document Type / Element Type / Data Type folder hierarchy for UMBFY Starter Kit.
/// </summary>
public static class SchemaFolderCatalog
{
    public const string RootName = "UMBFY Starter Kit";

    public const string Pages = "01 Pages";
    public const string Compositions = "02 Compositions";
    public const string Components = "03 Components";
    public const string ComponentSettings = "04 Component Settings";
    public const string SharedItems = "05 Shared Items";
    public const string SiteSettings = "06 Site Settings";
    public const string Internal = "07 Internal";

    public const string HeroesIntroductions = "Heroes & Introductions";
    public const string ContentText = "Content & Text";
    public const string FeaturesBenefits = "Features & Benefits";
    public const string CardsListings = "Cards & Listings";
    public const string MediaGalleries = "Media & Galleries";
    public const string ConversionCta = "Conversion & CTA";
    public const string SocialProof = "Social Proof";
    public const string InteractiveContent = "Interactive Content";
    public const string LayoutBlocks = "Layout";
    public const string Forms = "Forms";
    public const string HeaderFooterBuilder = "Header & Footer Builder";

    public const string DtContent = "Content";
    public const string DtMedia = "Media";
    public const string DtLinksButtons = "Links & Buttons";
    public const string DtPageBuilder = "Page Builder";
    public const string DtThemeAppearance = "Theme & Appearance";
    public const string DtLayoutResponsive = "Layout & Responsive";
    public const string DtSeoTracking = "SEO & Tracking";

    // Document type folder keys (1111 series)
    public static readonly Guid DocRootKey = Guid.Parse("a1000001-1111-4000-8000-000000000001");
    public static readonly Guid DocPagesKey = Guid.Parse("a1000001-1111-4000-8000-000000000010");
    public static readonly Guid DocCompositionsKey = Guid.Parse("a1000001-1111-4000-8000-000000000020");
    public static readonly Guid DocComponentsKey = Guid.Parse("a1000001-1111-4000-8000-000000000030");
    public static readonly Guid DocComponentSettingsKey = Guid.Parse("a1000001-1111-4000-8000-000000000040");
    public static readonly Guid DocSharedItemsKey = Guid.Parse("a1000001-1111-4000-8000-000000000050");
    public static readonly Guid DocSiteSettingsKey = Guid.Parse("a1000001-1111-4000-8000-000000000060");
    public static readonly Guid DocInternalKey = Guid.Parse("a1000001-1111-4000-8000-000000000070");
    public static readonly Guid DocHeroesKey = Guid.Parse("a1000001-1111-4000-8000-000000000031");
    public static readonly Guid DocContentTextKey = Guid.Parse("a1000001-1111-4000-8000-000000000032");
    public static readonly Guid DocFeaturesKey = Guid.Parse("a1000001-1111-4000-8000-000000000033");
    public static readonly Guid DocCardsKey = Guid.Parse("a1000001-1111-4000-8000-000000000034");
    public static readonly Guid DocMediaKey = Guid.Parse("a1000001-1111-4000-8000-000000000035");
    public static readonly Guid DocConversionKey = Guid.Parse("a1000001-1111-4000-8000-000000000036");
    public static readonly Guid DocSocialProofKey = Guid.Parse("a1000001-1111-4000-8000-000000000037");
    public static readonly Guid DocInteractiveKey = Guid.Parse("a1000001-1111-4000-8000-000000000038");

    // SK-08.9: the blocks that sat loose in "03 Components" and the Header/Footer Builder rows and items.
    public static readonly Guid DocLayoutBlocksKey = Guid.Parse("a1000001-1111-4000-8000-000000000039");
    public static readonly Guid DocFormsKey = Guid.Parse("a1000001-1111-4000-8000-00000000003a");
    public static readonly Guid DocHeaderFooterBuilderKey = Guid.Parse("a1000001-1111-4000-8000-00000000003b");

    // Element type folder keys (2222 series)
    public static readonly Guid ElRootKey = Guid.Parse("a1000001-2222-4000-8000-000000000001");
    public static readonly Guid ElComponentsKey = Guid.Parse("a1000001-2222-4000-8000-000000000030");
    public static readonly Guid ElComponentSettingsKey = Guid.Parse("a1000001-2222-4000-8000-000000000040");
    public static readonly Guid ElSharedItemsKey = Guid.Parse("a1000001-2222-4000-8000-000000000050");
    public static readonly Guid ElSiteSettingsKey = Guid.Parse("a1000001-2222-4000-8000-000000000060");
    public static readonly Guid ElInternalKey = Guid.Parse("a1000001-2222-4000-8000-000000000070");
    public static readonly Guid ElHeroesKey = Guid.Parse("a1000001-2222-4000-8000-000000000031");
    public static readonly Guid ElContentTextKey = Guid.Parse("a1000001-2222-4000-8000-000000000032");
    public static readonly Guid ElFeaturesKey = Guid.Parse("a1000001-2222-4000-8000-000000000033");
    public static readonly Guid ElCardsKey = Guid.Parse("a1000001-2222-4000-8000-000000000034");
    public static readonly Guid ElMediaKey = Guid.Parse("a1000001-2222-4000-8000-000000000035");
    public static readonly Guid ElConversionKey = Guid.Parse("a1000001-2222-4000-8000-000000000036");
    public static readonly Guid ElSocialProofKey = Guid.Parse("a1000001-2222-4000-8000-000000000037");
    public static readonly Guid ElInteractiveKey = Guid.Parse("a1000001-2222-4000-8000-000000000038");

    // Data type folder keys (3333 series)
    public static readonly Guid DtRootKey = Guid.Parse("a1000001-3333-4000-8000-000000000001");
    public static readonly Guid DtContentKey = Guid.Parse("a1000001-3333-4000-8000-000000000010");
    public static readonly Guid DtMediaKey = Guid.Parse("a1000001-3333-4000-8000-000000000020");
    public static readonly Guid DtLinksButtonsKey = Guid.Parse("a1000001-3333-4000-8000-000000000030");
    public static readonly Guid DtPageBuilderKey = Guid.Parse("a1000001-3333-4000-8000-000000000040");
    public static readonly Guid DtThemeAppearanceKey = Guid.Parse("a1000001-3333-4000-8000-000000000050");
    public static readonly Guid DtLayoutResponsiveKey = Guid.Parse("a1000001-3333-4000-8000-000000000060");
    public static readonly Guid DtSeoTrackingKey = Guid.Parse("a1000001-3333-4000-8000-000000000070");

    public static IReadOnlyList<(Guid Key, string Name, Guid? ParentKey)> DocumentTypeFolders { get; } =
    [
        (DocRootKey, RootName, null),
        (DocPagesKey, Pages, DocRootKey),
        (DocCompositionsKey, Compositions, DocRootKey),
        (DocComponentsKey, Components, DocRootKey),
        (DocComponentSettingsKey, ComponentSettings, DocRootKey),
        (DocSharedItemsKey, SharedItems, DocRootKey),
        (DocSiteSettingsKey, SiteSettings, DocRootKey),
        (DocInternalKey, Internal, DocRootKey),
        (DocHeroesKey, HeroesIntroductions, DocComponentsKey),
        (DocContentTextKey, ContentText, DocComponentsKey),
        (DocFeaturesKey, FeaturesBenefits, DocComponentsKey),
        (DocCardsKey, CardsListings, DocComponentsKey),
        (DocMediaKey, MediaGalleries, DocComponentsKey),
        (DocConversionKey, ConversionCta, DocComponentsKey),
        (DocSocialProofKey, SocialProof, DocComponentsKey),
        (DocInteractiveKey, InteractiveContent, DocComponentsKey),
        (DocLayoutBlocksKey, LayoutBlocks, DocComponentsKey),
        (DocFormsKey, Forms, DocComponentsKey),
        (DocHeaderFooterBuilderKey, HeaderFooterBuilder, DocComponentsKey),
    ];

    public static IReadOnlyList<(Guid Key, string Name, Guid? ParentKey)> ElementTypeFolders { get; } =
    [
        (ElRootKey, RootName, null),
        (ElComponentsKey, Components, ElRootKey),
        (ElComponentSettingsKey, ComponentSettings, ElRootKey),
        (ElSharedItemsKey, SharedItems, ElRootKey),
        (ElSiteSettingsKey, SiteSettings, ElRootKey),
        (ElInternalKey, Internal, ElRootKey),
        (ElHeroesKey, HeroesIntroductions, ElComponentsKey),
        (ElContentTextKey, ContentText, ElComponentsKey),
        (ElFeaturesKey, FeaturesBenefits, ElComponentsKey),
        (ElCardsKey, CardsListings, ElComponentsKey),
        (ElMediaKey, MediaGalleries, ElComponentsKey),
        (ElConversionKey, ConversionCta, ElComponentsKey),
        (ElSocialProofKey, SocialProof, ElComponentsKey),
        (ElInteractiveKey, InteractiveContent, ElComponentsKey),
    ];

    public static IReadOnlyList<(Guid Key, string Name, Guid? ParentKey)> DataTypeFolders { get; } =
    [
        (DtRootKey, RootName, null),
        (DtContentKey, DtContent, DtRootKey),
        (DtMediaKey, DtMedia, DtRootKey),
        (DtLinksButtonsKey, DtLinksButtons, DtRootKey),
        (DtPageBuilderKey, DtPageBuilder, DtRootKey),
        (DtThemeAppearanceKey, DtThemeAppearance, DtRootKey),
        (DtLayoutResponsiveKey, DtLayoutResponsive, DtRootKey),
        (DtSeoTrackingKey, DtSeoTracking, DtRootKey),
    ];
}
