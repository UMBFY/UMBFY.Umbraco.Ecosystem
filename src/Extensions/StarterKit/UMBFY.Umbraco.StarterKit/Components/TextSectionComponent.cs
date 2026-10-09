using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Production Text Section vertical-slice component (SK-05).
/// </summary>
public sealed class TextSectionComponent : IComponentDescriptor
{
    public static TextSectionComponent Instance { get; } = new();

    public string Id => StarterKitConstants.TextSectionComponentId;

    public string Name => "Text Section";

    public string Category => ComponentCategory.ContentAndText.Id;

    public string Description => "Introductory or body text section with optional button group.";

    public string Icon => "icon-article";

    public IReadOnlyList<string> Keywords { get; } = ["text", "content", "section", "body", "intro"];

    public string ContentSchemaReference => "umbfy.content.text-section/1";

    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;

    public string ContentElementAlias => ComponentSchemaAliases.TextSectionContent;

    public string SettingsElementAlias => ComponentSchemaAliases.TextSectionSettings;

    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new ComponentVariant("default", "Default", "Standard left-aligned text section layout."),
        new ComponentVariant("centered", "Centered", "Centered text alignment."),
    ];

    public string DefaultVariantId => "default";

    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;

    public ComponentCapability Capabilities =>
        ComponentCapability.SupportsVariants |
        ComponentCapability.SupportsAppearanceTokens |
        ComponentCapability.Previewable |
        ComponentCapability.SupportsButtonGroup |
        ComponentCapability.SupportsResponsive;

    public ComponentAppearanceSettings DefaultAppearance =>
        ComponentAppearanceSettings.TextSectionDefaults;

    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:text-section"];

    public string ViewFolder => "TextSection";

    public int CatalogSortOrder => 10;
}
