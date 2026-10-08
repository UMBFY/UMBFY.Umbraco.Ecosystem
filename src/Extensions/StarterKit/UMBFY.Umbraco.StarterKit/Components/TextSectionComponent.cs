using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Minimal demonstration component used to validate registry and package loading.
/// </summary>
public sealed class TextSectionComponent : IComponentDescriptor
{
    public static TextSectionComponent Instance { get; } = new();

    public string Id => StarterKitConstants.TextSectionComponentId;

    public string Name => "Text Section";

    public string Category => "Content";

    public string ContentSchemaReference => "umbfy.content.text-section/1";

    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.DefaultSchemaId;

    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } =
    [
        new ComponentVariant("default", "Default", "Standard text section layout."),
        new ComponentVariant("centered", "Centered", "Centered text alignment."),
    ];

    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;

    public ComponentCapability Capabilities =>
        ComponentCapability.SupportsVariants |
        ComponentCapability.SupportsAppearanceTokens |
        ComponentCapability.Previewable;

    public ComponentAppearanceSettings DefaultAppearance =>
        ComponentAppearanceSettings.TextSectionDefaults;
}
