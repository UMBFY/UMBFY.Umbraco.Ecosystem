using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Infrastructure.Scoping;
using ICoreScope = Umbraco.Cms.Core.Scoping.ICoreScope;
using ICoreScopeProvider = Umbraco.Cms.Core.Scoping.ICoreScopeProvider;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Removes element types and fields that earlier versions installed but nothing renders (SK-10).
/// Nothing is removed while it still holds or is referenced by data: a retired item that is in use is kept,
/// logged, and checked again on the next upgrade.
/// </summary>
public interface IStarterKitSchemaRetirement
{
    Task RetireAsync(List<string> changed, List<string> diagnostics, CancellationToken cancellationToken = default);
}

/// <summary>Answers "is this still in use?" from the database. Separate so the rules can be unit tested.</summary>
public interface IStarterKitSchemaUsageProbe
{
    /// <summary>True when a data type configuration or any stored value mentions the key (block data, pickers).</summary>
    bool IsKeyReferenced(Guid key);

    /// <summary>True when any document, media, member or element type property uses the data type.</summary>
    bool DataTypeInUse(Guid dataTypeKey);

    /// <summary>True when the property holds a value on any version of any document.</summary>
    bool PropertyHasValues(int propertyTypeId);

    /// <summary>True when a stored block of this element type holds a value for the property (element values live inside block JSON).</summary>
    bool BlockPropertyUsed(Guid elementTypeKey, string propertyAlias);
}

public sealed class StarterKitSchemaUsageProbe : IStarterKitSchemaUsageProbe
{
    private readonly IScopeProvider _scopes;

    public StarterKitSchemaUsageProbe(IScopeProvider scopes) => _scopes = scopes;

    public bool IsKeyReferenced(Guid key)
    {
        string dashed = "%" + key.ToString("D") + "%";
        string plain = "%" + key.ToString("N") + "%";
        using IScope scope = _scopes.CreateScope(autoComplete: true);
        return scope.Database.ExecuteScalar<int>(
                   "SELECT COUNT(*) FROM umbracoDataType WHERE config LIKE @0 OR config LIKE @1", dashed, plain) > 0
               || scope.Database.ExecuteScalar<int>(
                   "SELECT COUNT(*) FROM umbracoPropertyData WHERE textValue LIKE @0 OR textValue LIKE @1 OR varcharValue LIKE @0 OR varcharValue LIKE @1",
                   dashed, plain) > 0;
    }

    public bool DataTypeInUse(Guid dataTypeKey)
    {
        using IScope scope = _scopes.CreateScope(autoComplete: true);
        return scope.Database.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM cmsPropertyType pt INNER JOIN umbracoNode n ON n.id = pt.dataTypeId WHERE n.uniqueId = @0",
            dataTypeKey) > 0;
    }

    public bool PropertyHasValues(int propertyTypeId)
    {
        using IScope scope = _scopes.CreateScope(autoComplete: true);
        return scope.Database.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM umbracoPropertyData WHERE propertyTypeId = @0 AND (intValue IS NOT NULL OR decimalValue IS NOT NULL " +
            "OR dateValue IS NOT NULL OR (varcharValue IS NOT NULL AND varcharValue <> '') OR textValue IS NOT NULL)",
            propertyTypeId) > 0;
    }

    public bool BlockPropertyUsed(Guid elementTypeKey, string propertyAlias)
    {
        List<string> values;
        using (IScope scope = _scopes.CreateScope(autoComplete: true))
        {
            values = scope.Database.Fetch<string>(
                "SELECT textValue FROM umbracoPropertyData WHERE textValue LIKE @0", "%" + elementTypeKey.ToString("D") + "%");
        }

        return values.Any(v => BlockValues.HasValue(v, elementTypeKey, propertyAlias));
    }
}

/// <summary>Finds a property value of one element type inside stored Block List / Block Grid JSON.</summary>
public static class BlockValues
{
    public static bool HasValue(string? json, Guid elementTypeKey, string propertyAlias)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            return Walk(JsonNode.Parse(json), elementTypeKey, propertyAlias, depth: 0);
        }
        catch (JsonException)
        {
            // Not JSON we can read: assume it is in use, so nothing is removed.
            return true;
        }
    }

    private static bool Walk(JsonNode? node, Guid key, string alias, int depth)
    {
        if (node is null || depth > 64)
        {
            return false;
        }

        switch (node)
        {
            case JsonObject obj:
                if (obj["contentTypeKey"] is JsonValue typeKey && Guid.TryParse(typeKey.ToString(), out Guid found) && found == key)
                {
                    // Umbraco 15+: "values": [{ "alias": "x", "value": … }]; earlier: "x": … on the block itself.
                    if (obj["values"] is JsonArray entries
                        && entries.OfType<JsonObject>().Any(e => string.Equals(e["alias"]?.ToString(), alias, StringComparison.OrdinalIgnoreCase) && !IsEmpty(e["value"])))
                    {
                        return true;
                    }

                    if (obj.Any(p => string.Equals(p.Key, alias, StringComparison.OrdinalIgnoreCase) && !IsEmpty(p.Value)))
                    {
                        return true;
                    }
                }

                return obj.Any(p => Walk(p.Value, key, alias, depth + 1));
            case JsonArray array:
                return array.Any(item => Walk(item, key, alias, depth + 1));
            case JsonValue value when value.TryGetValue(out string? text) && text.TrimStart().StartsWith('{'):
                try
                {
                    return Walk(JsonNode.Parse(text), key, alias, depth + 1);
                }
                catch (JsonException)
                {
                    return false;
                }
            default:
                return false;
        }
    }

    private static bool IsEmpty(JsonNode? value) => value switch
    {
        null => true,
        JsonArray array => array.Count == 0,
        JsonObject obj => obj.Count == 0,
        JsonValue v when v.TryGetValue(out string? text) => string.IsNullOrWhiteSpace(text) || text is "[]" or "{}",
        _ => false,
    };
}

public sealed class StarterKitSchemaRetirement : IStarterKitSchemaRetirement
{
    private readonly IContentTypeService _contentTypes;
    private readonly IDataTypeService _dataTypes;
    private readonly IStarterKitSchemaUsageProbe _usage;
    private readonly ILogger<StarterKitSchemaRetirement> _logger;
    private readonly ICoreScopeProvider? _scopes;

    public StarterKitSchemaRetirement(
        IContentTypeService contentTypes,
        IDataTypeService dataTypes,
        IStarterKitSchemaUsageProbe usage,
        ILogger<StarterKitSchemaRetirement> logger,
        ICoreScopeProvider? scopes = null)
    {
        _contentTypes = contentTypes;
        _dataTypes = dataTypes;
        _usage = usage;
        _logger = logger;
        _scopes = scopes;
    }

    /// <summary>Takes the write lock before Umbraco reads, so SQLite cannot refuse the write (RELEASE-GATES §26).</summary>
    private async Task<T> LockedAsync<T>(Func<Task<T>> change)
    {
        using ICoreScope? scope = _scopes?.CreateCoreScope();
        scope?.WriteLock(Constants.Locks.ContentTypes);
        T result = await change().ConfigureAwait(false);
        scope?.Complete();
        return result;
    }

    public async Task RetireAsync(List<string> changed, List<string> diagnostics, CancellationToken cancellationToken = default)
    {
        foreach (Guid key in RetiredSchema.ElementTypes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await RetireElementTypeAsync(key, changed, diagnostics).ConfigureAwait(false);
        }

        foreach (RetiredProperty property in RetiredSchema.Properties)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await RetirePropertyAsync(property, changed, diagnostics).ConfigureAwait(false);
        }

        foreach (Guid key in RetiredSchema.DataTypes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await RetireDataTypeAsync(key, changed, diagnostics).ConfigureAwait(false);
        }
    }

    private async Task RetireDataTypeAsync(Guid key, List<string> changed, List<string> diagnostics)
    {
        if (await _dataTypes.GetAsync(key).ConfigureAwait(false) is not { } dataType)
        {
            return;
        }

        if (_usage.DataTypeInUse(key))
        {
            diagnostics.Add($"retire-kept:{dataType.Name}:used by a property");
            _logger.LogInformation("Kept the retired data type {Name}: a property uses it", dataType.Name);
            return;
        }

        string? name = dataType.Name;
        Attempt<IDataType?, DataTypeOperationStatus> delete =
            await LockedAsync(() => _dataTypes.DeleteAsync(key, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!delete.Success)
        {
            diagnostics.Add($"retire-failed:{name}:{delete.Status}");
            _logger.LogWarning("Could not remove the retired data type {Name}: {Status}", name, delete.Status);
            return;
        }

        changed.Add(name + ":retired");

        // Umbraco gives a second data type with the same name a " (1)" suffix: the package's own one gets its
        // name back once the retired one is gone (e.g. "UMBFY - Hero Variant (1)", the Hero's Style picker).
        if (!string.IsNullOrEmpty(name))
        {
            foreach (IDataType renamed in (await _dataTypes.GetAllAsync().ConfigureAwait(false))
                         .Where(d => string.Equals(d.Name, name + " (1)", StringComparison.Ordinal) && RetiredSchema.IsPackageDataType(d.Key)))
            {
                renamed.Name = name;
                Attempt<IDataType, DataTypeOperationStatus> update =
                    await LockedAsync(() => _dataTypes.UpdateAsync(renamed, Constants.Security.SuperUserKey)).ConfigureAwait(false);
                if (update.Success)
                {
                    changed.Add(name + ":renamed");
                }
            }
        }
    }

    private async Task RetireElementTypeAsync(Guid key, List<string> changed, List<string> diagnostics)
    {
        if (_contentTypes.Get(key) is not { } type)
        {
            return;
        }

        string? reason =
            _contentTypes.GetComposedOf(type.Id).Any() ? "used as a composition"
            : _contentTypes.HasContentNodes(type.Id) ? "has content"
            : _usage.IsKeyReferenced(key) ? "referenced by a data type or stored value"
            : null;
        if (reason is not null)
        {
            diagnostics.Add($"retire-kept:{type.Alias}:{reason}");
            _logger.LogInformation("Kept the retired element type {Alias}: {Reason}", type.Alias, reason);
            return;
        }

        ContentTypeOperationStatus delete =
            await LockedAsync(() => _contentTypes.DeleteAsync(key, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (delete == ContentTypeOperationStatus.Success)
        {
            changed.Add(type.Alias + ":retired");
        }
        else
        {
            diagnostics.Add($"retire-failed:{type.Alias}:{delete}");
            _logger.LogWarning("Could not remove the retired element type {Alias}: {Status}", type.Alias, delete);
        }
    }

    private async Task RetirePropertyAsync(RetiredProperty retired, List<string> changed, List<string> diagnostics)
    {
        if (_contentTypes.Get(retired.ContentTypeKey) is not { } type
            || type.PropertyTypes.FirstOrDefault(p => string.Equals(p.Alias, retired.Alias, StringComparison.OrdinalIgnoreCase)) is not { } property)
        {
            return;
        }

        // 0.78: a field nothing renders is removed even when content holds a value. On an element type the value
        // stays in the stored block JSON (only the field goes), so nothing is lost; a document type's field would
        // delete its values, so one in use is kept.
        bool inUse = type.IsElement ? _usage.BlockPropertyUsed(type.Key, property.Alias) : _usage.PropertyHasValues(property.Id);
        if (inUse && !type.IsElement)
        {
            diagnostics.Add($"retire-kept:{type.Alias}.{property.Alias}:has values");
            _logger.LogInformation("Kept the retired field {Alias}.{Property}: it holds values", type.Alias, property.Alias);
            return;
        }

        type.RemovePropertyType(property.Alias);
        Attempt<ContentTypeOperationStatus> update =
            await LockedAsync(() => _contentTypes.UpdateAsync(type, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (update.Success)
        {
            changed.Add($"{type.Alias}.{property.Alias}:retired");
            if (inUse)
            {
                diagnostics.Add($"retire-removed-unrendered:{type.Alias}.{property.Alias}");
                _logger.LogInformation("Removed the retired field {Alias}.{Property}: nothing renders it (its stored values stay in the block data)", type.Alias, property.Alias);
            }
        }
        else
        {
            diagnostics.Add($"retire-failed:{type.Alias}.{property.Alias}:{update.Result}");
            _logger.LogWarning("Could not remove the retired field {Alias}.{Property}: {Status}", type.Alias, property.Alias, update.Result);
        }
    }
}

public sealed record RetiredProperty(Guid ContentTypeKey, string Alias);

/// <summary>What 0.25.0 no longer installs. Keys and aliases are never reused for something else.</summary>
public static class RetiredSchema
{
    /// <summary>
    /// Element types from SK-06 that were never placed in a Block Grid, composition or picker. Header and footer
    /// are configured on Header/Footer nodes and Site Settings; columns use Two/Three Columns.
    /// </summary>
    public static IReadOnlyList<Guid> ElementTypes { get; } =
    [
        ComponentSchemaAliases.HeaderSettingsKey,
        ComponentSchemaAliases.FooterSettingsKey,
        ComponentSchemaAliases.ColumnsSettingsKey,
        ComponentSchemaAliases.SiteSettingsKey,
    ];

    /// <summary>
    /// SK-08.9: data types no property uses. Component Variant and Hero Variant were the first Style dropdowns
    /// (settings now use one Style picker per block); Alignment and Section Appearance were never placed.
    /// </summary>
    public static IReadOnlyList<Guid> DataTypes { get; } =
    [
        StarterKitDataTypeCatalog.ComponentVariantKey,
        StarterKitDataTypeCatalog.HeroVariantKey,
        StarterKitDataTypeCatalog.AlignmentKey,
        StarterKitDataTypeCatalog.SectionAppearanceKey,

        // Its only field (umbfyButton.colorToken) is retired below; a button's Style sets its colours.
        StarterKitDataTypeCatalog.ColorTokenPickerKey,

        // Section Styles were retired in 0.69 (colour schemes are the only section colour model); no property ever
        // used either picker. Content Styles stay, through the Typography picker.
        StarterKitDataTypeCatalog.ContentStylePickerKey,
        StarterKitDataTypeCatalog.SectionStylePickerKey,
    ];

    /// <summary>Data types the package created: fixed a1000001 keys, or the per-component Style pickers.</summary>
    public static bool IsPackageDataType(Guid key) =>
        key.ToString().StartsWith("a1000001-", StringComparison.OrdinalIgnoreCase) ||
        key == SiteBuilderAliases.VariantDataTypeKey(StarterKitConstants.HeroSliderComponentId) ||
        StarterKitComponentSchemaInstaller.ComponentSettings.Any(c => SiteBuilderAliases.VariantDataTypeKey(c.ComponentId) == key);

    /// <summary>Fields that nothing renders, removed even when blocks hold a value (0.78).</summary>
    public static IReadOnlyList<RetiredProperty> Properties { get; } =
    [
        // Never read: cards come from the Items field.
        new(ComponentSchemaAliases.CardGridContentKey, "dataSource"),

        // Never rendered and duplicated the button's Style (primary, secondary, …), which sets its colours.
        new(ComponentSchemaAliases.ButtonElementKey, "colorToken"),

        // Cards in a grid always share the row height, so the switch changed nothing.
        new(ComponentSchemaAliases.CardGridSettingsKey, "equalHeight"),

        // Only shown for links inside a dropdown or mega menu (Menu Sub Item keeps it); never in the top bar.
        // (0.95: a Menu Item's Icon is installed again, in its Bottom Dock tab: the dock shows it.)
        new(SiteBuilderAliases.MenuItemElementKey, SiteBuilderAliases.MenuItemDescription),

        // Never read: overlay strength lives on Style → Background (and Hero background/video variants).
        new(ComponentSchemaAliases.HeroSettingsKey, "overlay"),

        // (0.78: Hero Heading Style and Intro Text Style are no longer retired. The Hero renders both, and since 0.77
        // Heading Style leaves tag, size and alignment to the Heading editor, as on every headed block.)

        // (0.70 retired Intro Text Style on Tabs and Video, which had no introduction then. Both have a Description
        // now, so it is installed again: Video since 0.92, Tabs since 0.93.)

        // Text Colour retired everywhere: dark / image / brand backgrounds switch via umbfy-on-dark.
        // The picker invited non-text tokens (Accent Foreground, surfaces) and fought auto-contrast. 0.78: no longer
        // rendered at all (on dark backgrounds it was ignored; on light ones the stored values made text unreadable).
        .. TextTokenRetirements,
    ];

    /// <summary>Every settings element that previously installed a Text Colour (textToken) field.</summary>
    private static IEnumerable<RetiredProperty> TextTokenRetirements =>
        StarterKitComponentSchemaInstaller.ComponentSettings
            .Select(c => new RetiredProperty(c.SettingsKey, "textToken"))
            .Append(new RetiredProperty(SiteBuilderAliases.SectionBlockSettingsKey, "textToken"))
            .Append(new RetiredProperty(SiteBuilderAliases.TwoColumnsSettingsKey, "textToken"))
            .Append(new RetiredProperty(SiteBuilderAliases.ThreeColumnsSettingsKey, "textToken"))
            .Append(new RetiredProperty(SiteBuilderAliases.ContactFormSettingsKey, "textToken"))
            .Append(new RetiredProperty(SiteBuilderAliases.NewsletterSettingsKey, "textToken"))
            .Append(new RetiredProperty(SiteBuilderAliases.SearchResultsSettingsKey, "textToken"))
            .Append(new RetiredProperty(HeaderBuilderAliases.RowSettingsKey, "textToken"))
            .Append(new RetiredProperty(FooterBuilderAliases.RowSettingsKey, "textToken"));
}
