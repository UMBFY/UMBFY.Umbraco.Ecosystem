namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Stable component catalogue categories for future backoffice UI and Block Grid grouping.
/// </summary>
public sealed record ComponentCategory(
    string Id,
    string DisplayName,
    string Description,
    int SortOrder,
    string Icon)
{
    public static ComponentCategory HeroesAndIntroductions { get; } =
        new("heroes", "Heroes & Introductions", "Introductory and hero sections.", 10, "icon-picture");

    public static ComponentCategory ContentAndText { get; } =
        new("content", "Content & Text", "Editorial text and rich content sections.", 20, "icon-article");

    public static ComponentCategory FeaturesAndBenefits { get; } =
        new("features", "Features & Benefits", "Feature grids and benefit callouts.", 30, "icon-grid");

    public static ComponentCategory CardsAndListings { get; } =
        new("cards", "Cards & Listings", "Card layouts and listing components.", 40, "icon-thumbnail-list");

    public static ComponentCategory MediaAndGalleries { get; } =
        new("media", "Media & Galleries", "Media and gallery presentations.", 50, "icon-pictures-alt");

    public static ComponentCategory ConversionAndCta { get; } =
        new("cta", "Conversion & CTA", "Calls to action and conversion blocks.", 60, "icon-trophy");

    public static ComponentCategory LayoutAndStructure { get; } =
        new("layout", "Layout & Structure", "Structural layout helpers.", 70, "icon-layout");

    public static ComponentCategory NavigationAndGlobal { get; } =
        new("navigation", "Navigation & Global", "Headers, footers, and navigation.", 80, "icon-navigation");

    public static ComponentCategory AdvancedAndIntegrations { get; } =
        new("advanced", "Advanced & Integrations", "Advanced and integration components.", 90, "icon-plugin");

    public static IReadOnlyList<ComponentCategory> All { get; } =
    [
        HeroesAndIntroductions,
        ContentAndText,
        FeaturesAndBenefits,
        CardsAndListings,
        MediaAndGalleries,
        ConversionAndCta,
        LayoutAndStructure,
        NavigationAndGlobal,
        AdvancedAndIntegrations,
    ];

    public static ComponentCategory? TryGet(string id) =>
        All.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Categorized catalogue over the component registry.
/// </summary>
public interface IComponentCatalog
{
    IReadOnlyList<ComponentCategory> Categories { get; }

    IReadOnlyList<IComponentDescriptor> GetByCategory(string categoryId);

    IReadOnlyList<IComponentDescriptor> Search(string? query);

    IReadOnlyList<IComponentDescriptor> FilterByCapability(ComponentCapability required);
}

public sealed class ComponentCatalog : IComponentCatalog
{
    private readonly IComponentRegistry _registry;

    public ComponentCatalog(IComponentRegistry registry)
    {
        _registry = registry;
    }

    public IReadOnlyList<ComponentCategory> Categories => ComponentCategory.All;

    public IReadOnlyList<IComponentDescriptor> GetByCategory(string categoryId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryId);
        return _registry.GetAll()
            .Where(c => string.Equals(c.Category, categoryId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.CatalogSortOrder)
            .ThenBy(c => c.Name, StringComparer.Ordinal)
            .ToArray();
    }

    public IReadOnlyList<IComponentDescriptor> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return _registry.GetAll()
                .OrderBy(c => c.CatalogSortOrder)
                .ThenBy(c => c.Name, StringComparer.Ordinal)
                .ToArray();
        }

        string needle = query.Trim();
        return _registry.GetAll()
            .Where(c =>
                c.Name.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                c.Description.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                c.Id.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                c.Keywords.Any(k => k.Contains(needle, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(c => c.CatalogSortOrder)
            .ToArray();
    }

    public IReadOnlyList<IComponentDescriptor> FilterByCapability(ComponentCapability required) =>
        _registry.GetAll()
            .Where(c => (c.Capabilities & required) == required)
            .OrderBy(c => c.CatalogSortOrder)
            .ToArray();
}
