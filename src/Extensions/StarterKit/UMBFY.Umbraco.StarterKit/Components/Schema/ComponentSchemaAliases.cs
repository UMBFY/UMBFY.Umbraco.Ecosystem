namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Stable Umbraco Element Type / Document Type aliases for SK-05/SK-06.
/// Distinct from UMBFY component ids.
/// </summary>
public static class ComponentSchemaAliases
{
    // SK-05
    public const string TextSectionContent = "umbfyTextSection";
    public const string TextSectionSettings = "umbfyTextSectionSettings";
    public const string Button = "umbfyButton";
    public const string ButtonGroup = "umbfyButtonGroup";
    public const string SectionSettings = "umbfySectionSettings";

    // SK-06
    public const string HeroContent = "umbfyHero";
    public const string HeroSettings = "umbfyHeroSettings";
    public const string HeaderSettings = "umbfyHeaderSettings";
    public const string NavigationSettings = "umbfyNavigationSettings";
    public const string FooterSettings = "umbfyFooterSettings";
    public const string Branding = "umbfyBranding";
    public const string ColumnsSettings = "umbfyColumnsSettings";
    public const string SocialLink = "umbfySocialLink";
    public const string Breadcrumbs = "umbfyBreadcrumbs";
    public const string SiteSettings = "umbfySiteSettings";

    public const string DemoDocumentType = "umbfySk05DemoPage";
    public const string DemoSk06DocumentType = "umbfySk06DemoPage";
    public const string DemoBlockGridProperty = "umbfyBlocks";
    public const string DemoBlockGridDataType = "UMBFY Starter Kit Block Grid";
    public const string ButtonGroupDataType = "UMBFY - Button Group";

    /// <summary>Umbraco 14+ Block Grid property editor UI alias required on data types.</summary>
    public const string BlockGridPropertyEditorUiAlias = "Umb.PropertyEditorUi.BlockGrid";

    public const string SchemaInstallerVersion = "starter-kit-component-schema-v2";

    public static readonly Guid TextSectionContentKey = Guid.Parse("a1000001-0005-4000-8000-000000000001");
    public static readonly Guid TextSectionSettingsKey = Guid.Parse("a1000001-0005-4000-8000-000000000002");
    public static readonly Guid ButtonElementKey = Guid.Parse("a1000001-0005-4000-8000-000000000003");
    public static readonly Guid DemoDocumentTypeKey = Guid.Parse("a1000001-0005-4000-8000-000000000010");
    public static readonly Guid DemoBlockGridDataTypeKey = Guid.Parse("a1000001-0005-4000-8000-000000000020");

    public static readonly Guid HeroContentKey = Guid.Parse("a1000001-0006-4000-8000-000000000001");
    public static readonly Guid HeroSettingsKey = Guid.Parse("a1000001-0006-4000-8000-000000000002");
    public static readonly Guid HeaderSettingsKey = Guid.Parse("a1000001-0006-4000-8000-000000000003");
    public static readonly Guid FooterSettingsKey = Guid.Parse("a1000001-0006-4000-8000-000000000004");
    public static readonly Guid ColumnsSettingsKey = Guid.Parse("a1000001-0006-4000-8000-000000000005");
    public static readonly Guid SocialLinkKey = Guid.Parse("a1000001-0006-4000-8000-000000000006");
    public static readonly Guid ButtonGroupDataTypeKey = Guid.Parse("a1000001-0006-4000-8000-000000000020");
    public static readonly Guid DemoSk06DocumentTypeKey = Guid.Parse("a1000001-0006-4000-8000-000000000010");
    public static readonly Guid SiteSettingsKey = Guid.Parse("a1000001-0006-4000-8000-000000000030");
}
