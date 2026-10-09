namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Stable Umbraco Element Type / Document Type aliases for SK-05 vertical slice.
/// Distinct from UMBFY component ids.
/// </summary>
public static class ComponentSchemaAliases
{
    public const string TextSectionContent = "umbfyTextSection";
    public const string TextSectionSettings = "umbfyTextSectionSettings";
    public const string Button = "umbfyButton";
    public const string ButtonGroup = "umbfyButtonGroup";
    public const string SectionSettings = "umbfySectionSettings";

    public const string DemoDocumentType = "umbfySk05DemoPage";
    public const string DemoBlockGridProperty = "umbfyBlocks";
    public const string DemoBlockGridDataType = "UMBFY Starter Kit Block Grid";

    public const string SchemaInstallerVersion = "starter-kit-component-schema-v1";

    // Deterministic keys for idempotent provisioning
    public static readonly Guid TextSectionContentKey = Guid.Parse("a1000001-0005-4000-8000-000000000001");
    public static readonly Guid TextSectionSettingsKey = Guid.Parse("a1000001-0005-4000-8000-000000000002");
    public static readonly Guid ButtonElementKey = Guid.Parse("a1000001-0005-4000-8000-000000000003");
    public static readonly Guid DemoDocumentTypeKey = Guid.Parse("a1000001-0005-4000-8000-000000000010");
    public static readonly Guid DemoBlockGridDataTypeKey = Guid.Parse("a1000001-0005-4000-8000-000000000020");
}
