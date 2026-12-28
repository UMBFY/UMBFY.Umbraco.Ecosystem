using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Reusable component contract used by the registry, catalogue, and rendering pipeline.
/// </summary>
public interface IComponentDescriptor
{
    string Id { get; }

    string Name { get; }

    string Category { get; }

    string Description { get; }

    string Icon { get; }

    IReadOnlyList<string> Keywords { get; }

    string ContentSchemaReference { get; }

    string AppearanceSettingsSchemaReference { get; }

    /// <summary>Umbraco Element Type alias for content (distinct from component id).</summary>
    string ContentElementAlias { get; }

    /// <summary>Umbraco Element Type alias for settings.</summary>
    string SettingsElementAlias { get; }

    IReadOnlyList<ComponentVariant> SupportedVariants { get; }

    string DefaultVariantId { get; }

    RenderingStrategy RenderingStrategy { get; }

    ComponentCapability Capabilities { get; }

    ComponentAppearanceSettings DefaultAppearance { get; }

    /// <summary>Logical CSS dependency keys (theme-css, component css ids). Deduplicated at render time.</summary>
    IReadOnlyList<string> RequiredAssetDependencies { get; }

    /// <summary>Razor partial path template relative to Partials/Umbfy/Components/{folder}/.</summary>
    string ViewFolder { get; }

    int CatalogSortOrder { get; }
}
