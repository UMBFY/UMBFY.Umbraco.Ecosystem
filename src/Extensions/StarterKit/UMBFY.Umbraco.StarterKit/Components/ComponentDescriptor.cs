using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Immutable component descriptor implementation.
/// </summary>
public sealed record ComponentDescriptor(
    string Id,
    string Name,
    string Category,
    string ContentSchemaReference,
    string AppearanceSettingsSchemaReference,
    IReadOnlyList<ComponentVariant> SupportedVariants,
    RenderingStrategy RenderingStrategy,
    ComponentCapability Capabilities,
    ComponentAppearanceSettings DefaultAppearance) : IComponentDescriptor;
