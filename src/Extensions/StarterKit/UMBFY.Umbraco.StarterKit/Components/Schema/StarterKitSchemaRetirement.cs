using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Infrastructure.Scoping;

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
    private readonly IStarterKitSchemaUsageProbe _usage;
    private readonly ILogger<StarterKitSchemaRetirement> _logger;

    public StarterKitSchemaRetirement(
        IContentTypeService contentTypes,
        IStarterKitSchemaUsageProbe usage,
        ILogger<StarterKitSchemaRetirement> logger)
    {
        _contentTypes = contentTypes;
        _usage = usage;
        _logger = logger;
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
            await _contentTypes.DeleteAsync(key, Constants.Security.SuperUserKey).ConfigureAwait(false);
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

        bool inUse = type.IsElement ? _usage.BlockPropertyUsed(type.Key, property.Alias) : _usage.PropertyHasValues(property.Id);
        if (inUse)
        {
            diagnostics.Add($"retire-kept:{type.Alias}.{property.Alias}:has values");
            _logger.LogInformation("Kept the retired field {Alias}.{Property}: it holds values", type.Alias, property.Alias);
            return;
        }

        type.RemovePropertyType(property.Alias);
        Attempt<ContentTypeOperationStatus> update =
            await _contentTypes.UpdateAsync(type, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (update.Success)
        {
            changed.Add($"{type.Alias}.{property.Alias}:retired");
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

    /// <summary>Fields that no renderer reads.</summary>
    public static IReadOnlyList<RetiredProperty> Properties { get; } =
    [
        // Never read: cards come from the Items field.
        new(ComponentSchemaAliases.CardGridContentKey, "dataSource"),

        // Never rendered and duplicated the button's Style (primary, secondary, …), which sets its colours.
        new(ComponentSchemaAliases.ButtonElementKey, "colorToken"),

        // Cards in a grid always share the row height, so the switch changed nothing.
        new(ComponentSchemaAliases.CardGridSettingsKey, "equalHeight"),

        // Only shown for links inside a dropdown or mega menu (Menu Sub Item keeps both); never in the top bar.
        new(SiteBuilderAliases.MenuItemElementKey, SiteBuilderAliases.MenuItemDescription),
        new(SiteBuilderAliases.MenuItemElementKey, SiteBuilderAliases.MenuItemIcon),
    ];
}
