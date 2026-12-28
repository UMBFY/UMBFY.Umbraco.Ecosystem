using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// 0.104 (#438): a packaged component plus the layouts a developer registered for it. The packaged descriptor is
/// never changed: this wraps it, so the built-in layouts, their order and everything else about the component stay
/// exactly as the package shipped them.
/// </summary>
internal sealed class ExtendedComponentDescriptor : IComponentDescriptor
{
    private readonly IComponentDescriptor _inner;

    internal ExtendedComponentDescriptor(IComponentDescriptor inner, IReadOnlyList<CustomComponentVariant> added)
    {
        _inner = inner;
        AddedVariants = added;
        SupportedVariants = [.. inner.SupportedVariants, .. added.Select(v => new ComponentVariant(v.Id, v.Name, v.Description))];
        RequiredAssetDependencies =
        [
            .. inner.RequiredAssetDependencies,
            .. added.SelectMany(v => v.AssetDependencies ?? [])
                .Where(a => !inner.RequiredAssetDependencies.Contains(a, StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal),
        ];
    }

    internal IReadOnlyList<CustomComponentVariant> AddedVariants { get; }

    public string Id => _inner.Id;

    public string Name => _inner.Name;

    public string Category => _inner.Category;

    public string Description => _inner.Description;

    public string Icon => _inner.Icon;

    public IReadOnlyList<string> Keywords => _inner.Keywords;

    public string ContentSchemaReference => _inner.ContentSchemaReference;

    public string AppearanceSettingsSchemaReference => _inner.AppearanceSettingsSchemaReference;

    public string ContentElementAlias => _inner.ContentElementAlias;

    public string SettingsElementAlias => _inner.SettingsElementAlias;

    public IReadOnlyList<ComponentVariant> SupportedVariants { get; }

    public string DefaultVariantId => _inner.DefaultVariantId;

    public RenderingStrategy RenderingStrategy => _inner.RenderingStrategy;

    public ComponentCapability Capabilities => _inner.Capabilities;

    public ComponentAppearanceSettings DefaultAppearance => _inner.DefaultAppearance;

    public IReadOnlyList<string> RequiredAssetDependencies { get; }

    public string ViewFolder => _inner.ViewFolder;

    public int CatalogSortOrder => _inner.CatalogSortOrder;
}

/// <summary>
/// 0.104 (#438): turns what developers registered into the layouts a component offers. A layout the rules refuse,
/// one that names a component that is not there, and one whose id a component already uses are each left out and
/// said so in the log: a bad registration costs that one layout, never the start of the site.
/// </summary>
public static class CustomComponentVariants
{
    /// <summary>
    /// Returns the layouts to add, by component id, dropping the ones that cannot be used. <paramref name="known"/>
    /// answers whether a component exists and which layout ids it already has.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<CustomComponentVariant>> Accept(
        IEnumerable<CustomComponentVariant> registered,
        Func<string, IReadOnlyList<string>?> known,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(registered);
        ArgumentNullException.ThrowIfNull(known);

        Dictionary<string, List<CustomComponentVariant>> accepted = new(StringComparer.Ordinal);
        HashSet<string> seen = new(StringComparer.Ordinal);

        foreach (CustomComponentVariant variant in registered)
        {
            string? refusal = CustomComponentVariantRules.Reject(variant);
            if (refusal is not null)
            {
                logger?.LogWarning("UMBFY custom layout not registered: {Reason}", refusal);
                continue;
            }

            IReadOnlyList<string>? existing = known(variant.ComponentId);
            if (existing is null)
            {
                logger?.LogWarning(
                    "UMBFY custom layout {Layout} names component {Component}, which is not registered; it was left out",
                    variant.Id,
                    variant.ComponentId);
                continue;
            }

            if (existing.Contains(variant.Id, StringComparer.OrdinalIgnoreCase))
            {
                logger?.LogWarning(
                    "UMBFY custom layout {Layout} is already a layout of {Component}; it was left out",
                    variant.Id,
                    variant.ComponentId);
                continue;
            }

            if (!seen.Add(variant.ComponentId + "|" + variant.Id))
            {
                logger?.LogWarning(
                    "UMBFY custom layout {Layout} was registered for {Component} more than once; the first one stands",
                    variant.Id,
                    variant.ComponentId);
                continue;
            }

            if (!accepted.TryGetValue(variant.ComponentId, out List<CustomComponentVariant>? list))
            {
                list = [];
                accepted[variant.ComponentId] = list;
            }

            list.Add(variant);
        }

        return accepted.ToDictionary(p => p.Key, p => (IReadOnlyList<CustomComponentVariant>)p.Value, StringComparer.Ordinal);
    }

    /// <summary>The component as it is, or wrapped so it also offers the layouts registered for it.</summary>
    public static IComponentDescriptor Extend(IComponentDescriptor component, IReadOnlyList<CustomComponentVariant>? added)
    {
        ArgumentNullException.ThrowIfNull(component);
        return added is { Count: > 0 } ? new ExtendedComponentDescriptor(component, added) : component;
    }
}
