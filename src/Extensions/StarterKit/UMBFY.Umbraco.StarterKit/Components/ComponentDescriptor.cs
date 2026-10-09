using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Immutable component descriptor implementation.
/// </summary>
public sealed class ComponentDescriptor : IComponentDescriptor
{
    public ComponentDescriptor(
        string id,
        string name,
        string category,
        string contentSchemaReference,
        string appearanceSettingsSchemaReference,
        IReadOnlyList<ComponentVariant> supportedVariants,
        RenderingStrategy renderingStrategy,
        ComponentCapability capabilities,
        ComponentAppearanceSettings defaultAppearance,
        string description = "",
        string icon = "icon-document",
        IReadOnlyList<string>? keywords = null,
        string? contentElementAlias = null,
        string? settingsElementAlias = null,
        string defaultVariantId = "default",
        IReadOnlyList<string>? requiredAssetDependencies = null,
        string? viewFolder = null,
        int catalogSortOrder = 100)
    {
        Id = id;
        Name = name;
        Category = category;
        Description = description;
        Icon = icon;
        Keywords = keywords ?? Array.Empty<string>();
        ContentSchemaReference = contentSchemaReference;
        AppearanceSettingsSchemaReference = appearanceSettingsSchemaReference;
        SupportedVariants = supportedVariants;
        RenderingStrategy = renderingStrategy;
        Capabilities = capabilities;
        DefaultAppearance = defaultAppearance;
        DefaultVariantId = defaultVariantId;
        RequiredAssetDependencies = requiredAssetDependencies ?? ["theme-css"];
        ViewFolder = string.IsNullOrWhiteSpace(viewFolder) ? InferViewFolder(id) : viewFolder;
        ContentElementAlias = string.IsNullOrWhiteSpace(contentElementAlias) ? InferAlias(id, "Content") : contentElementAlias;
        SettingsElementAlias = string.IsNullOrWhiteSpace(settingsElementAlias) ? InferAlias(id, "Settings") : settingsElementAlias;
        CatalogSortOrder = catalogSortOrder;
    }

    public string Id { get; }
    public string Name { get; }
    public string Category { get; }
    public string Description { get; }
    public string Icon { get; }
    public IReadOnlyList<string> Keywords { get; }
    public string ContentSchemaReference { get; }
    public string AppearanceSettingsSchemaReference { get; }
    public string ContentElementAlias { get; }
    public string SettingsElementAlias { get; }
    public IReadOnlyList<ComponentVariant> SupportedVariants { get; }
    public string DefaultVariantId { get; }
    public RenderingStrategy RenderingStrategy { get; }
    public ComponentCapability Capabilities { get; }
    public ComponentAppearanceSettings DefaultAppearance { get; }
    public IReadOnlyList<string> RequiredAssetDependencies { get; }
    public string ViewFolder { get; }
    public int CatalogSortOrder { get; }

    private static string InferViewFolder(string id)
    {
        int last = id.LastIndexOf('.');
        string leaf = last >= 0 ? id[(last + 1)..] : id;
        return string.Concat(leaf.Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
    }

    private static string InferAlias(string id, string suffix)
    {
        string folder = InferViewFolder(id);
        return "umbfy" + folder + suffix;
    }
}
