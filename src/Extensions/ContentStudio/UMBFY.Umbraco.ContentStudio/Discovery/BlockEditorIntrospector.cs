using System.Text.Json;
using System.Text.Json.Nodes;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.Discovery;

/// <summary>
/// Read-only Block Grid / Block List introspection. Uses typed configuration where available and
/// ConfigurationData JSON for fields Umbraco does not surface on the typed model (labels, area allowances).
/// </summary>
public sealed class BlockEditorIntrospector
{
    public const int MaxAreaNestingDepth = 8;

    public BlockEditorProfile? TryCreate(
        IDataType dataType,
        IReadOnlyDictionary<Guid, string> elementAliasesByKey)
    {
        ArgumentNullException.ThrowIfNull(dataType);

        if (string.Equals(dataType.EditorAlias, Constants.PropertyEditors.Aliases.BlockGrid, StringComparison.Ordinal))
        {
            return FromBlockGrid(dataType, elementAliasesByKey);
        }

        if (string.Equals(dataType.EditorAlias, Constants.PropertyEditors.Aliases.BlockList, StringComparison.Ordinal))
        {
            return FromBlockList(dataType, elementAliasesByKey);
        }

        return null;
    }

    private static BlockEditorProfile FromBlockGrid(
        IDataType dataType,
        IReadOnlyDictionary<Guid, string> elementAliasesByKey)
    {
        BlockGridConfiguration? typed = dataType.ConfigurationObject as BlockGridConfiguration;
        JsonArray blocksJson = ReadArray(dataType, "blocks");
        IReadOnlyList<BlockTypeCapability> blocks = blocksJson.Count > 0
            ? blocksJson.OfType<JsonObject>().Select(b => MapGridBlock(b, elementAliasesByKey, depth: 0)).ToArray()
            : typed?.Blocks?.Select(b => MapTypedGridBlock(b, elementAliasesByKey)).ToArray()
              ?? [];

        return new BlockEditorProfile
        {
            DataTypeKey = dataType.Key,
            DataTypeName = dataType.Name ?? dataType.Key.ToString("D"),
            PropertyEditorAlias = dataType.EditorAlias,
            Kind = PropertyEditorKind.BlockGrid,
            GridColumns = typed?.GridColumns ?? ReadInt(dataType, "gridColumns"),
            MinBlocks = typed?.ValidationLimit?.Min,
            MaxBlocks = typed?.ValidationLimit?.Max,
            Blocks = blocks,
        };
    }

    private static BlockEditorProfile FromBlockList(
        IDataType dataType,
        IReadOnlyDictionary<Guid, string> elementAliasesByKey)
    {
        BlockListConfiguration? typed = dataType.ConfigurationObject as BlockListConfiguration;
        JsonArray blocksJson = ReadArray(dataType, "blocks");
        IReadOnlyList<BlockTypeCapability> blocks;
        if (blocksJson.Count > 0)
        {
            blocks = blocksJson.OfType<JsonObject>().Select(b => new BlockTypeCapability
            {
                ContentElementTypeKey = ReadGuid(b, "contentElementTypeKey") ?? Guid.Empty,
                ContentElementTypeAlias = AliasOrNull(elementAliasesByKey, ReadGuid(b, "contentElementTypeKey")),
                SettingsElementTypeKey = ReadGuid(b, "settingsElementTypeKey"),
                SettingsElementTypeAlias = AliasOrNull(elementAliasesByKey, ReadGuid(b, "settingsElementTypeKey")),
                Label = b["label"]?.GetValue<string>(),
                Areas = [],
            }).Where(b => b.ContentElementTypeKey != Guid.Empty).ToArray();
        }
        else
        {
            blocks = typed?.Blocks?.Select(b => new BlockTypeCapability
            {
                ContentElementTypeKey = b.ContentElementTypeKey,
                ContentElementTypeAlias = AliasOrNull(elementAliasesByKey, b.ContentElementTypeKey),
                SettingsElementTypeKey = b.SettingsElementTypeKey,
                SettingsElementTypeAlias = b.SettingsElementTypeKey is Guid settings
                    ? AliasOrNull(elementAliasesByKey, settings)
                    : null,
                Areas = [],
            }).ToArray() ?? [];
        }

        return new BlockEditorProfile
        {
            DataTypeKey = dataType.Key,
            DataTypeName = dataType.Name ?? dataType.Key.ToString("D"),
            PropertyEditorAlias = dataType.EditorAlias,
            Kind = PropertyEditorKind.BlockList,
            MinBlocks = typed?.ValidationLimit?.Min,
            MaxBlocks = typed?.ValidationLimit?.Max,
            Blocks = blocks,
        };
    }

    private static BlockTypeCapability MapTypedGridBlock(
        BlockGridConfiguration.BlockGridBlockConfiguration block,
        IReadOnlyDictionary<Guid, string> elementAliasesByKey) =>
        new()
        {
            ContentElementTypeKey = block.ContentElementTypeKey,
            ContentElementTypeAlias = AliasOrNull(elementAliasesByKey, block.ContentElementTypeKey),
            SettingsElementTypeKey = block.SettingsElementTypeKey,
            SettingsElementTypeAlias = block.SettingsElementTypeKey is Guid settings
                ? AliasOrNull(elementAliasesByKey, settings)
                : null,
            AllowAtRoot = block.AllowAtRoot,
            AllowInAreas = block.AllowInAreas,
            Areas = (block.Areas ?? []).Select(a => new BlockAreaCapability
            {
                Key = a.Key,
                Alias = a.Alias ?? string.Empty,
                Min = a.MinAllowed,
                Max = a.MaxAllowed,
                ColumnSpan = a.ColumnSpan,
                AllowedElementTypeKeys = [],
                AllowedElementTypeAliases = [],
            }).ToArray(),
        };

    private static BlockTypeCapability MapGridBlock(
        JsonObject block,
        IReadOnlyDictionary<Guid, string> elementAliasesByKey,
        int depth)
    {
        Guid contentKey = ReadGuid(block, "contentElementTypeKey") ?? Guid.Empty;
        Guid? settingsKey = ReadGuid(block, "settingsElementTypeKey");
        IReadOnlyList<BlockAreaCapability> areas = [];
        if (depth < MaxAreaNestingDepth && block["areas"] is JsonArray areaNodes)
        {
            areas = areaNodes.OfType<JsonObject>().Select(a => MapArea(a, elementAliasesByKey)).ToArray();
        }

        return new BlockTypeCapability
        {
            ContentElementTypeKey = contentKey,
            ContentElementTypeAlias = AliasOrNull(elementAliasesByKey, contentKey),
            SettingsElementTypeKey = settingsKey,
            SettingsElementTypeAlias = AliasOrNull(elementAliasesByKey, settingsKey),
            Label = block["label"]?.GetValue<string>(),
            AllowAtRoot = block["allowAtRoot"]?.GetValue<bool>(),
            AllowInAreas = block["allowInAreas"]?.GetValue<bool>(),
            Areas = areas,
        };
    }

    private static BlockAreaCapability MapArea(
        JsonObject area,
        IReadOnlyDictionary<Guid, string> elementAliasesByKey)
    {
        Guid[] allowedKeys = (area["specifiedAllowance"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .Select(a => ReadGuid(a, "elementTypeKey"))
            .Where(k => k is Guid g && g != Guid.Empty)
            .Select(k => k!.Value)
            .Distinct()
            .ToArray();

        return new BlockAreaCapability
        {
            Key = ReadGuid(area, "key") ?? Guid.Empty,
            Alias = area["alias"]?.GetValue<string>() ?? string.Empty,
            Min = area["minAllowed"]?.GetValue<int>(),
            Max = area["maxAllowed"]?.GetValue<int>(),
            ColumnSpan = area["columnSpan"]?.GetValue<int>(),
            AllowedElementTypeKeys = allowedKeys,
            AllowedElementTypeAliases = allowedKeys
                .Select(k => AliasOrNull(elementAliasesByKey, k))
                .Where(a => a is not null)
                .Cast<string>()
                .ToArray(),
        };
    }

    private static JsonArray ReadArray(IDataType dataType, string key)
    {
        if (dataType.ConfigurationData is null
            || !dataType.ConfigurationData.TryGetValue(key, out object? value)
            || value is null)
        {
            return [];
        }

        try
        {
            return JsonSerializer.SerializeToNode(value) as JsonArray ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static int? ReadInt(IDataType dataType, string key)
    {
        if (dataType.ConfigurationData is null
            || !dataType.ConfigurationData.TryGetValue(key, out object? value)
            || value is null)
        {
            return null;
        }

        return value switch
        {
            int i => i,
            long l => (int)l,
            JsonElement el when el.TryGetInt32(out int i) => i,
            _ => int.TryParse(value.ToString(), out int parsed) ? parsed : null,
        };
    }

    private static Guid? ReadGuid(JsonObject node, string property)
    {
        string? raw = node[property]?.GetValue<string>();
        return Guid.TryParse(raw, out Guid key) ? key : null;
    }

    private static string? AliasOrNull(IReadOnlyDictionary<Guid, string> map, Guid? key) =>
        key is Guid g && map.TryGetValue(g, out string? alias) ? alias : null;
}
