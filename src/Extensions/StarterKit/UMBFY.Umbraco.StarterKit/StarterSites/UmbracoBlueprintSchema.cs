using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.StarterSites;

/// <summary>Snapshot of the installed content/data types used for one import.</summary>
public sealed class UmbracoBlueprintSchema : IBlueprintSchema
{
    private readonly Dictionary<string, BlueprintContentType> _byAlias;
    private readonly Dictionary<Guid, BlueprintContentType> _byKey;

    private UmbracoBlueprintSchema(IEnumerable<BlueprintContentType> types)
    {
        BlueprintContentType[] all = types.ToArray();
        _byAlias = all.ToDictionary(t => t.Alias, StringComparer.OrdinalIgnoreCase);
        _byKey = all.ToDictionary(t => t.Key);
    }

    public BlueprintContentType? Get(string alias) => _byAlias.GetValueOrDefault(alias);

    public BlueprintContentType? Get(Guid key) => _byKey.GetValueOrDefault(key);

    public static async Task<UmbracoBlueprintSchema> LoadAsync(IContentTypeService contentTypes, IDataTypeService dataTypes)
    {
        Dictionary<Guid, IDataType> dataTypeMap = (await dataTypes.GetAllAsync().ConfigureAwait(false)).ToDictionary(d => d.Key);
        List<BlueprintContentType> types = [];
        foreach (IContentType contentType in contentTypes.GetAll())
        {
            Dictionary<string, BlueprintProperty> properties = new(StringComparer.Ordinal);
            foreach (IPropertyType property in contentType.CompositionPropertyTypes)
            {
                if (!dataTypeMap.TryGetValue(property.DataTypeKey, out IDataType? dataType))
                {
                    continue;
                }

                properties[property.Alias] = Describe(property.Alias, dataType);
            }

            types.Add(new BlueprintContentType(contentType.Key, contentType.Alias, properties));
        }

        return new UmbracoBlueprintSchema(types);
    }

    private static BlueprintProperty Describe(string alias, IDataType dataType)
    {
        List<Guid> allowed = [];
        Dictionary<Guid, BlueprintGridBlock> grid = [];
        switch (dataType.ConfigurationObject)
        {
            case BlockListConfiguration list:
                allowed.AddRange(list.Blocks.Select(b => b.ContentElementTypeKey));
                break;
            case BlockGridConfiguration gridConfig:
                foreach (BlockGridConfiguration.BlockGridBlockConfiguration block in gridConfig.Blocks)
                {
                    grid[block.ContentElementTypeKey] = new BlueprintGridBlock(
                        block.ContentElementTypeKey,
                        block.SettingsElementTypeKey,
                        (block.Areas ?? [])
                            .Where(a => !string.IsNullOrWhiteSpace(a.Alias))
                            .ToDictionary(a => a.Alias!, a => a.Key, StringComparer.OrdinalIgnoreCase));
                }

                allowed.AddRange(grid.Keys);
                break;
        }

        return new BlueprintProperty(alias, dataType.EditorAlias, allowed, grid);
    }
}
