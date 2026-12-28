using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.PropertyRules.Domain.Schema;
using UMBFY.Umbraco.PropertyRules.Internal;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.PropertyRules.Schema;

/// <summary>
/// Reads Document Type and Element Type schema from Umbraco's own content type service.
/// <para>
/// Element Types are ordinary <see cref="IContentType"/> instances with
/// <see cref="IContentTypeBase.IsElement"/> set, so one service covers both and the
/// package needs no special handling for blocks at the schema level.
/// </para>
/// </summary>
public sealed class UmbracoContentTypeSchemaProvider : IContentTypeSchemaProvider
{
    private readonly IContentTypeService _contentTypes;
    private readonly IDataTypeService _dataTypes;
    private readonly ILogger<UmbracoContentTypeSchemaProvider> _logger;

    /// <summary>Creates the provider.</summary>
    public UmbracoContentTypeSchemaProvider(
        IContentTypeService contentTypes,
        IDataTypeService dataTypes,
        ILogger<UmbracoContentTypeSchemaProvider> logger)
    {
        _contentTypes = Guard.NotNull(contentTypes);
        _dataTypes = Guard.NotNull(dataTypes);
        _logger = Guard.NotNull(logger);
    }

    /// <inheritdoc />
    public async Task<ContentTypeSchema?> GetAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IContentType? contentType = _contentTypes.Get(contentTypeKey);
        if (contentType is null)
        {
            return null;
        }

        return await MapAsync(contentType, includeProperties: true, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentTypeSchema>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var schemas = new List<ContentTypeSchema>();

        // Properties are deliberately left out here: the central management view only needs
        // names and keys for its filters, and loading every property of every content type
        // on a large installation would be the expensive query this package is supposed to
        // avoid.
        foreach (IContentType contentType in _contentTypes.GetAll().OrderBy(type => type.Name))
        {
            cancellationToken.ThrowIfCancellationRequested();
            schemas.Add(await MapAsync(contentType, includeProperties: false, cancellationToken)
                .ConfigureAwait(false));
        }

        return schemas;
    }

    private async Task<ContentTypeSchema> MapAsync(
        IContentType contentType,
        bool includeProperties,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<PropertyDefinition> properties = includeProperties
            ? await MapPropertiesAsync(contentType, cancellationToken).ConfigureAwait(false)
            : Array.Empty<PropertyDefinition>();

        return new ContentTypeSchema
        {
            Key = contentType.Key,
            Alias = contentType.Alias,
            Name = contentType.Name ?? contentType.Alias,
            Icon = contentType.Icon,
            IsElement = contentType.IsElement,
            VariesByCulture = contentType.Variations.HasFlag(ContentVariation.Culture),
            Properties = properties,
        };
    }

    private async Task<IReadOnlyList<PropertyDefinition>> MapPropertiesAsync(
        IContentType contentType,
        CancellationToken cancellationToken)
    {
        // CompositionPropertyTypes includes properties inherited from compositions, which
        // is what an administrator sees in the editor and therefore what a rule may target.
        IPropertyType[] propertyTypes = contentType.CompositionPropertyTypes.ToArray();

        // Resolve each distinct data type once for its editor UI alias, which the picker
        // maps to an icon. A content type with 100 properties sharing 10 data types makes
        // 10 lookups, not 100.
        Dictionary<Guid, string?> editorUiAliases = await ResolveEditorUiAliasesAsync(
                propertyTypes.Select(property => property.DataTypeKey).Distinct().ToArray(),
                cancellationToken)
            .ConfigureAwait(false);

        var ownAliases = contentType.PropertyTypes
            .Select(property => property.Alias)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Dictionary<int, PropertyGroup> groupsById = contentType.CompositionPropertyGroups
            .GroupBy(group => group.Id)
            .ToDictionary(group => group.Key, group => group.First());

        var definitions = new List<PropertyDefinition>(propertyTypes.Length);

        foreach (IPropertyType property in propertyTypes)
        {
            PropertyGroup? group = property.PropertyGroupId?.Value is int groupId
                && groupsById.TryGetValue(groupId, out PropertyGroup? resolved)
                    ? resolved
                    : null;

            editorUiAliases.TryGetValue(property.DataTypeKey, out string? editorUiAlias);

            definitions.Add(new PropertyDefinition
            {
                Key = property.Key,
                Alias = property.Alias,
                Name = property.Name ?? property.Alias,
                Description = property.Description,
                EditorAlias = property.PropertyEditorAlias,
                EditorUiAlias = editorUiAlias,
                GroupName = group?.Name,
                GroupAlias = group?.Alias,
                SortOrder = property.SortOrder,
                IsMandatory = property.Mandatory,
                VariesByCulture = property.Variations.HasFlag(ContentVariation.Culture),
                VariesBySegment = property.Variations.HasFlag(ContentVariation.Segment),
                IsInherited = !ownAliases.Contains(property.Alias),
                DeclaringContentTypeAlias = ownAliases.Contains(property.Alias) ? contentType.Alias : null,
            });
        }

        return definitions
            .OrderBy(property => property.GroupName ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(property => property.SortOrder)
            .ThenBy(property => property.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private async Task<Dictionary<Guid, string?>> ResolveEditorUiAliasesAsync(
        IReadOnlyList<Guid> keys,
        CancellationToken cancellationToken)
    {
        var resolved = new Dictionary<Guid, string?>();

        foreach (Guid key in keys)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                IDataType? dataType = await _dataTypes.GetAsync(key).ConfigureAwait(false);
                if (dataType is not null)
                {
                    resolved[key] = dataType.EditorUiAlias;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // An unresolvable data type costs the picker its icon hint, nothing more.
                // Degrade rather than fail the whole schema read.
                _logger.LogDebug(
                    ex,
                    "Property Rules could not resolve data type {DataTypeKey} while reading schema.",
                    key);
            }
        }

        return resolved;
    }
}
