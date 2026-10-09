using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.PageBuilder;

namespace UMBFY.Umbraco.StarterKit.Components.BlockGrid;

/// <summary>
/// Maps UMBFY component ids to Umbraco Block Grid element aliases.
/// </summary>
public sealed class BlockGridComponentMapper : IBlockGridIntegrationBoundary
{
    private readonly IComponentRegistry _registry;

    public BlockGridComponentMapper(IComponentRegistry registry)
    {
        _registry = registry;
    }

    public string? TryMapComponentToElementAlias(string componentId)
    {
        if (!_registry.TryGet(componentId, out IComponentDescriptor? component) || component is null)
        {
            return null;
        }

        return component.ContentElementAlias;
    }

    public string? TryMapComponentToSettingsAlias(string componentId)
    {
        if (!_registry.TryGet(componentId, out IComponentDescriptor? component) || component is null)
        {
            return null;
        }

        return component.SettingsElementAlias;
    }

    public string? TryMapElementAliasToComponentId(string elementAlias)
    {
        return _registry.GetAll()
            .FirstOrDefault(c => string.Equals(c.ContentElementAlias, elementAlias, StringComparison.OrdinalIgnoreCase))
            ?.Id;
    }

    public static string TextSectionContentAlias => ComponentSchemaAliases.TextSectionContent;

    public static string TextSectionSettingsAlias => ComponentSchemaAliases.TextSectionSettings;
}
