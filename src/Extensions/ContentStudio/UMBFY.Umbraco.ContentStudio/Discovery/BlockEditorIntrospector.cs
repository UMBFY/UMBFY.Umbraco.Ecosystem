using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.Discovery;

/// <summary>
/// Read-only Block Grid / Block List introspection. Prefers ConfigurationData JSON for area
/// allowances (typed Umbraco models omit <c>specifiedAllowance</c>). Empty JSON allowance is
/// <see cref="AreaAllowanceKind.Open"/>; typed fallback without allowance data is
/// <see cref="AreaAllowanceKind.Unknown"/> — never silently prohibited.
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
            return FromBlockGrid(dataType, elementAliasesByKey);

        if (string.Equals(dataType.EditorAlias, Constants.PropertyEditors.Aliases.BlockList, StringComparison.Ordinal))
            return FromBlockList(dataType, elementAliasesByKey);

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
            : typed?.Blocks?.Select(b => MapTypedGridBlock(b, elementAliasesByKey, dataType)).ToArray()
              ?? [];

        var profile = new BlockEditorProfile
        {
            DataTypeKey = dataType.Key,
            DataTypeName = dataType.Name ?? dataType.Key.ToString("D"),
            PropertyEditorAlias = dataType.EditorAlias,
            Kind = PropertyEditorKind.BlockGrid,
            GridColumns = typed?.GridColumns ?? ReadInt(dataType, "gridColumns"),
            MinBlocks = typed?.ValidationLimit?.Min ?? ReadNestedInt(dataType, "validationLimit", "min"),
            MaxBlocks = typed?.ValidationLimit?.Max ?? ReadNestedInt(dataType, "validationLimit", "max"),
            Blocks = blocks,
        };
        profile.ConfigurationFingerprint = ComputeConfigurationFingerprint(profile);
        return profile;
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

#pragma warning disable CS0618 // UseSingleBlockMode is obsolete but still present on U17/U18 typed config.
        bool? useSingleBlockMode = typed?.UseSingleBlockMode ?? ReadBool(dataType, "useSingleBlockMode");
#pragma warning restore CS0618

        var profile = new BlockEditorProfile
        {
            DataTypeKey = dataType.Key,
            DataTypeName = dataType.Name ?? dataType.Key.ToString("D"),
            PropertyEditorAlias = dataType.EditorAlias,
            Kind = PropertyEditorKind.BlockList,
            MinBlocks = typed?.ValidationLimit?.Min ?? ReadNestedInt(dataType, "validationLimit", "min"),
            MaxBlocks = typed?.ValidationLimit?.Max ?? ReadNestedInt(dataType, "validationLimit", "max"),
            // Typed U17/U18 BlockListConfiguration has no UseInlineEditor; JSON may still expose it.
            UseInlineEditor = ReadBool(dataType, "useInlineEditor"),
            UseSingleBlockMode = useSingleBlockMode,
            Blocks = blocks,
        };
        profile.ConfigurationFingerprint = ComputeConfigurationFingerprint(profile);
        return profile;
    }

    private static BlockTypeCapability MapTypedGridBlock(
        BlockGridConfiguration.BlockGridBlockConfiguration block,
        IReadOnlyDictionary<Guid, string> elementAliasesByKey,
        IDataType dataType)
    {
        // Prefer JSON area nodes for the same content key so specifiedAllowance is not lost.
        JsonObject? jsonBlock = FindJsonBlock(dataType, block.ContentElementTypeKey);
        if (jsonBlock is not null)
            return MapGridBlock(jsonBlock, elementAliasesByKey, depth: 0);

        return new BlockTypeCapability
        {
            ContentElementTypeKey = block.ContentElementTypeKey,
            ContentElementTypeAlias = AliasOrNull(elementAliasesByKey, block.ContentElementTypeKey),
            SettingsElementTypeKey = block.SettingsElementTypeKey,
            SettingsElementTypeAlias = block.SettingsElementTypeKey is Guid settings
                ? AliasOrNull(elementAliasesByKey, settings)
                : null,
            AllowAtRoot = block.AllowAtRoot,
            AllowInAreas = block.AllowInAreas,
            AreaGridColumns = block.AreaGridColumns,
            // Column/row span options live in JSON only on U17/U18 typed models.
            Areas = (block.Areas ?? []).Select(a => new BlockAreaCapability
            {
                Key = a.Key,
                Alias = a.Alias ?? string.Empty,
                Min = a.MinAllowed,
                Max = a.MaxAllowed,
                ColumnSpan = a.ColumnSpan,
                RowSpan = a.RowSpan,
                // Typed model without allowance payload → unknown, not empty-restricted.
                AllowanceKind = AreaAllowanceKind.Unknown,
                AllowedElementTypeKeys = [],
                AllowedElementTypeAliases = [],
            }).ToArray(),
        };
    }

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

        int[] columnSpanOptions = [];
        int? minColumnSpan = null;
        int? maxColumnSpan = null;
        bool columnSpanOptionsUnknown = false;
        if (block["columnSpanOptions"] is JsonArray opts)
        {
            if (opts.Count > 0)
            {
                int entryCount = opts.Count;
                columnSpanOptions = opts.OfType<JsonObject>()
                    .Select(o => o["columnSpan"]?.GetValue<int>())
                    .Where(v => v.HasValue)
                    .Select(v => v!.Value)
                    .Distinct()
                    .OrderBy(v => v)
                    .ToArray();
                // Malformed / partially parsed options are Unknown — never invent permissive 1–12 defaults.
                if (columnSpanOptions.Length == 0 || columnSpanOptions.Length < entryCount)
                {
                    columnSpanOptionsUnknown = true;
                    columnSpanOptions = [];
                    minColumnSpan = null;
                    maxColumnSpan = null;
                }
                else
                {
                    minColumnSpan = columnSpanOptions.Min();
                    maxColumnSpan = columnSpanOptions.Max();
                }
            }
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
            ColumnSpan = block["columnSpan"]?.GetValue<int>(),
            RowSpan = block["rowSpan"]?.GetValue<int>(),
            MinColumnSpan = minColumnSpan,
            MaxColumnSpan = maxColumnSpan,
            ColumnSpanOptions = columnSpanOptions,
            ColumnSpanOptionsUnknown = columnSpanOptionsUnknown,
            RowMinSpan = block["rowMinSpan"]?.GetValue<int>(),
            RowMaxSpan = block["rowMaxSpan"]?.GetValue<int>(),
            AreaGridColumns = block["areaGridColumns"]?.GetValue<int>(),
            Areas = areas,
        };
    }

    private static BlockAreaCapability MapArea(
        JsonObject area,
        IReadOnlyDictionary<Guid, string> elementAliasesByKey)
    {
        bool hasAllowanceProperty = area.ContainsKey("specifiedAllowance");
        JsonNode? allowanceNode = hasAllowanceProperty ? area["specifiedAllowance"] : null;
        string allowanceKind;
        Guid[] allowedKeys = [];
        BlockAreaElementAllowance[] elementAllowances = [];

        if (!hasAllowanceProperty)
        {
            allowanceKind = AreaAllowanceKind.Unknown;
        }
        else if (allowanceNode is not JsonArray allowance)
        {
            // null / object / string / number — never treat as Open.
            allowanceKind = AreaAllowanceKind.Unknown;
        }
        else if (allowance.Count == 0)
        {
            // Genuinely empty JSON array — native Umbraco open-to-AllowInAreas semantics.
            allowanceKind = AreaAllowanceKind.Open;
        }
        else
        {
            var parsed = new List<BlockAreaElementAllowance>();
            bool anyMalformed = false;
            foreach (JsonNode? entry in allowance)
            {
                if (entry is not JsonObject obj)
                {
                    // Partially malformed arrays must not silently drop bad entries.
                    anyMalformed = true;
                    continue;
                }

                Guid? key = ReadGuid(obj, "elementTypeKey");
                if (key is null || key == Guid.Empty)
                {
                    anyMalformed = true;
                    continue;
                }

                parsed.Add(new BlockAreaElementAllowance
                {
                    ElementTypeKey = key.Value,
                    ElementTypeAlias = AliasOrNull(elementAliasesByKey, key),
                    MinAllowed = obj["minAllowed"]?.GetValue<int>(),
                    MaxAllowed = obj["maxAllowed"]?.GetValue<int>(),
                });
            }

            if (anyMalformed || parsed.Count == 0)
            {
                // Any malformed entry (or none parseable) ⇒ Unknown, never Open/Restricted.
                allowanceKind = AreaAllowanceKind.Unknown;
                elementAllowances = [];
                allowedKeys = [];
            }
            else
            {
                allowanceKind = AreaAllowanceKind.Restricted;
                elementAllowances = parsed
                    .GroupBy(p => p.ElementTypeKey)
                    .Select(g => g.First())
                    .ToArray();
                allowedKeys = elementAllowances.Select(p => p.ElementTypeKey).ToArray();
            }
        }

        return new BlockAreaCapability
        {
            Key = ReadGuid(area, "key") ?? Guid.Empty,
            Alias = area["alias"]?.GetValue<string>() ?? string.Empty,
            CreateLabel = area["createLabel"]?.GetValue<string>(),
            Min = area["minAllowed"]?.GetValue<int>(),
            Max = area["maxAllowed"]?.GetValue<int>(),
            ColumnSpan = area["columnSpan"]?.GetValue<int>(),
            RowSpan = area["rowSpan"]?.GetValue<int>(),
            MinColumnSpan = area["minColumnSpan"]?.GetValue<int>(),
            MaxColumnSpan = area["maxColumnSpan"]?.GetValue<int>(),
            AllowanceKind = allowanceKind,
            AllowedElementTypeKeys = allowedKeys,
            AllowedElementTypeAliases = allowedKeys
                .Select(k => AliasOrNull(elementAliasesByKey, k))
                .Where(a => a is not null)
                .Cast<string>()
                .ToArray(),
            ElementAllowances = elementAllowances,
        };
    }

    private static JsonObject? FindJsonBlock(IDataType dataType, Guid contentElementTypeKey)
    {
        foreach (JsonObject block in ReadArray(dataType, "blocks").OfType<JsonObject>())
        {
            if (ReadGuid(block, "contentElementTypeKey") == contentElementTypeKey)
                return block;
        }

        return null;
    }

    private static string ComputeConfigurationFingerprint(BlockEditorProfile profile)
    {
        var sb = new StringBuilder(512);
        sb.Append(profile.DataTypeKey).Append('|')
            .Append(profile.Kind).Append('|')
            .Append(profile.GridColumns).Append('|')
            .Append(profile.MinBlocks).Append('|')
            .Append(profile.MaxBlocks).Append('|')
            .Append(profile.UseInlineEditor).Append('|')
            .Append(profile.UseSingleBlockMode).Append(';');
        foreach (BlockTypeCapability block in profile.Blocks.OrderBy(b => b.ContentElementTypeKey))
        {
            // Include label as configuration identity so editor renames invalidate fingerprints
            // even when placement/allowance structure is otherwise unchanged.
            sb.Append(block.ContentElementTypeKey).Append(':')
                .Append(block.SettingsElementTypeKey).Append(':')
                .Append(block.Label ?? string.Empty).Append(':')
                .Append(block.AllowAtRoot).Append(':')
                .Append(block.AllowInAreas).Append(':')
                .Append(block.ColumnSpan).Append(':')
                .Append(block.RowSpan).Append(':')
                .Append(block.MinColumnSpan).Append(':')
                .Append(block.MaxColumnSpan).Append(':')
                .Append(string.Join(',', block.ColumnSpanOptions)).Append(':')
                .Append(block.ColumnSpanOptionsUnknown).Append(':')
                .Append(block.RowMinSpan).Append(':')
                .Append(block.RowMaxSpan).Append(':')
                .Append(block.AreaGridColumns).Append('|');
            foreach (BlockAreaCapability area in block.Areas.OrderBy(a => a.Key))
            {
                sb.Append(area.Key).Append('/')
                    .Append(area.Alias).Append('/')
                    .Append(area.CreateLabel ?? string.Empty).Append('/')
                    .Append(area.AllowanceKind).Append('/')
                    .Append(area.Min).Append('-').Append(area.Max).Append('/')
                    .Append(area.ColumnSpan).Append('x').Append(area.RowSpan).Append('/')
                    .Append(area.MinColumnSpan).Append('-').Append(area.MaxColumnSpan).Append('/')
                    .Append(string.Join(',', area.AllowedElementTypeKeys.OrderBy(k => k))).Append('/')
                    .Append(string.Join(',', area.ElementAllowances
                        .OrderBy(e => e.ElementTypeKey)
                        .Select(e => $"{e.ElementTypeKey}:{e.MinAllowed}-{e.MaxAllowed}"))).Append(';');
            }
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();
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

        return CoerceInt(value);
    }

    private static int? ReadNestedInt(IDataType dataType, string parentKey, string childKey)
    {
        if (dataType.ConfigurationData is null
            || !dataType.ConfigurationData.TryGetValue(parentKey, out object? value)
            || value is null)
        {
            return null;
        }

        try
        {
            if (JsonSerializer.SerializeToNode(value) is JsonObject obj)
                return obj[childKey]?.GetValue<int>();
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static bool? ReadBool(IDataType dataType, string key)
    {
        if (dataType.ConfigurationData is null
            || !dataType.ConfigurationData.TryGetValue(key, out object? value)
            || value is null)
        {
            return null;
        }

        return value switch
        {
            bool b => b,
            JsonElement el when el.ValueKind is JsonValueKind.True or JsonValueKind.False => el.GetBoolean(),
            _ => bool.TryParse(value.ToString(), out bool parsed) ? parsed : null,
        };
    }

    private static int? CoerceInt(object value) =>
        value switch
        {
            int i => i,
            long l => (int)l,
            JsonElement el when el.TryGetInt32(out int i) => i,
            _ => int.TryParse(value.ToString(), out int parsed) ? parsed : null,
        };

    private static Guid? ReadGuid(JsonObject node, string property)
    {
        string? raw = node[property]?.GetValue<string>();
        return Guid.TryParse(raw, out Guid key) ? key : null;
    }

    private static string? AliasOrNull(IReadOnlyDictionary<Guid, string> map, Guid? key) =>
        key is Guid g && map.TryGetValue(g, out string? alias) ? alias : null;
}
