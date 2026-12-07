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
        new ComponentVariant("default", "Standard", "Heading, introduction and text across the container."),
        new ComponentVariant("centered", "Centred", "Everything centred: short statements and introductions."),
        new ComponentVariant("narrow", "Reading Width", "Text kept to a comfortable line length (about 70 characters), for longer reads."),
        new ComponentVariant("split", "Heading Beside", "Heading and introduction on the left, the text and buttons on the right (stacked on phones)."),
        new ComponentVariant("columns", "Two Columns", "The text flows over two columns on desktops (one on phones)."),
        new ComponentVariant("highlight", "Highlight Box", "Text in a tinted panel with an accent edge, for notices and key messages."),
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
