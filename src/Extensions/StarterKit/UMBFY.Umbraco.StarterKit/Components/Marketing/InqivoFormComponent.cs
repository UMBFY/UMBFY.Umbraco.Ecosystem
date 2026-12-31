using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

internal sealed class InqivoFormComponent : IComponentDescriptor
{
    internal static InqivoFormComponent Instance { get; } = new();
    public string Id => StarterKitConstants.InqivoFormComponentId;
    public string Name => "Inqivo Form";
    public string Category => ComponentCategory.ConversionAndCta.Id;
    public string Description => "Place a published Inqivo form on this page.";
    public string Icon => "icon-form";
    public IReadOnlyList<string> Keywords { get; } = ["form", "inqivo", "submission"];
    public string ContentSchemaReference => "umbfy.content.inqivo-form/1";
    public string AppearanceSettingsSchemaReference => ComponentAppearanceSettings.ExtendedSchemaId;
    public string ContentElementAlias => ComponentSchemaAliases.InqivoFormContent;
    public string SettingsElementAlias => ComponentSchemaAliases.InqivoFormSettings;
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; } = [new("standard", "Standard", "Published form with section styling.")];
    public string DefaultVariantId => "standard";
    public RenderingStrategy RenderingStrategy => RenderingStrategy.RazorPartial;
    public ComponentCapability Capabilities => ComponentCapability.SupportsAppearanceTokens | ComponentCapability.SupportsResponsive | ComponentCapability.Previewable;
    public ComponentAppearanceSettings DefaultAppearance => ComponentAppearanceSettings.TextSectionDefaults;
    public IReadOnlyList<string> RequiredAssetDependencies { get; } = ["theme-css", "component:inqivo-form"];
    public string ViewFolder => "InqivoForm";
    public int CatalogSortOrder => 54;
}
