using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Reusable component contract used by the registry and later page builder phases.
/// </summary>
public interface IComponentDescriptor
{
    string Id { get; }

    string Name { get; }

    string Category { get; }

    string ContentSchemaReference { get; }

    string AppearanceSettingsSchemaReference { get; }

    IReadOnlyList<ComponentVariant> SupportedVariants { get; }

    RenderingStrategy RenderingStrategy { get; }

    ComponentCapability Capabilities { get; }

    ComponentAppearanceSettings DefaultAppearance { get; }
}
