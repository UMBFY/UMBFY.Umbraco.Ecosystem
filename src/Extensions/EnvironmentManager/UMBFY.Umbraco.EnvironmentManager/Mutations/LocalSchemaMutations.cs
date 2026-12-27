using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Security;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentTypeEditing;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.ContentTypeEditing;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Infrastructure.Scoping;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.EnvironmentManager.Mutations;

/// <summary>
/// Makes data types and document types on this site equal to those in a snapshot, completely: also what the snapshot no
/// longer has is taken away. Document types go through the service the backoffice uses, with the same validation.
/// </summary>
public sealed class LocalSchemaMutations(
    IContentTypeService contentTypes,
    IContentTypeEditingService editing,
    IDataTypeService dataTypes,
    ITemplateService templates,
    PropertyEditorCollection editors,
    IConfigurationEditorJsonSerializer serializer,
    IScopeProvider scopes)
{
    private static readonly Guid User = Constants.Security.SuperUserKey;

    /// <param name="existing">Null to create it.</param>
    /// <param name="canonicalData">From the snapshot.</param>
    public async Task ApplyDataTypeAsync(IDataType? existing, string canonicalData)
    {
        DataTypePayload payload = DataTypePayload.Parse(canonicalData);
        if (!editors.TryGet(payload.EditorAlias, out IDataEditor? editor))
        {
            throw new InvalidOperationException(
                $"This site does not have the property editor '{payload.EditorAlias}'. Install the package it comes from first.");
        }

        JsonObject? here = existing is null ? null : JsonSerializer.SerializeToNode(existing.ConfigurationData) as JsonObject;
        JsonObject configuration = DataTypePayload.KeepSecrets(
            payload.Configuration,
            here,
            SensitiveConfigurationFilter.RedactedPlaceholder);

        IDataType dataType = existing ?? new DataType(editor, serializer, Constants.System.Root) { Key = payload.Key };
        dataType.Editor = editor;
        dataType.EditorUiAlias = payload.EditorUiAlias;
        dataType.Name = payload.Name;
        dataType.ConfigurationData = serializer.Deserialize<Dictionary<string, object>>(configuration.ToJsonString()) ?? [];
        if (Enum.TryParse(payload.DatabaseType, ignoreCase: true, out ValueStorageType storage))
        {
            dataType.DatabaseType = storage;
        }

        Attempt<IDataType, DataTypeOperationStatus> saved = await scopes
            .WriteAsync(() => existing is null ? dataTypes.CreateAsync(dataType, User) : dataTypes.UpdateAsync(dataType, User))
            .ConfigureAwait(false);
        if (!saved.Success)
        {
            throw new InvalidOperationException($"Umbraco refused the data type '{payload.Name}': {saved.Status}.");
        }
    }

    /// <param name="existing">Null to create it.</param>
    /// <param name="canonicalData">From the snapshot.</param>
    /// <param name="isElement">Whether it is an element type.</param>
    public async Task ApplyContentTypeAsync(IContentType? existing, string canonicalData, bool isElement)
    {
        ContentTypePayload payload = ContentTypePayload.Parse(canonicalData);

        // In one transaction: a type that is only half changed is worse than one that is not.
        using IScope scope = scopes.CreateWriteScope();
        IContentType type = existing is null
            ? await CreateAsync(payload, isElement).ConfigureAwait(false)
            : await TakeOverKeysAsync(existing, payload).ConfigureAwait(false);

        // Also after creating, because a type can only allow itself below itself once it exists.
        if (existing is not null || AllowsItself(payload))
        {
            var model = new ContentTypeUpdateModel { Alias = payload.Alias, Name = payload.Name ?? payload.Alias };
            await FillAsync(model, payload, type, isElement).ConfigureAwait(false);
            Ensure(await editing.UpdateAsync(type, model, User).ConfigureAwait(false), payload);
        }

        scope.Complete();
    }

    private static bool AllowsItself(ContentTypePayload payload) =>
        payload.AllowedContentTypes?.Any(t => t.Key == payload.Key || Same(t.Alias, payload.Alias)) == true;

    private async Task<IContentType> CreateAsync(ContentTypePayload payload, bool isElement)
    {
        var model = new ContentTypeCreateModel { Key = payload.Key, Alias = payload.Alias, Name = payload.Name ?? payload.Alias };
        await FillAsync(model, payload, existing: null, isElement).ConfigureAwait(false);
        return Ensure(await editing.CreateAsync(model, User).ConfigureAwait(false), payload);
    }

    /// <summary>
    /// The editing service goes by key: a property with another key would be removed, with all its content, and added
    /// again empty. When both sites have a property by the same alias it is the same one, so it takes the key first.
    /// </summary>
    private async Task<IContentType> TakeOverKeysAsync(IContentType type, ContentTypePayload payload)
    {
        bool changed = false;
        foreach (ContentTypePayload.Property property in PropertiesOf(payload))
        {
            IPropertyType? here = type.PropertyTypes.FirstOrDefault(p => Same(p.Alias, property.Alias));
            if (here is not null && here.Key != property.Key && type.PropertyTypes.All(p => p.Key != property.Key))
            {
                here.Key = property.Key;
                changed = true;
            }
        }

        foreach (ContentTypePayload.Group group in payload.PropertyGroups)
        {
            PropertyGroup? here = type.PropertyGroups.FirstOrDefault(g => Same(g.Alias, group.Alias));
            if (here is not null && here.Key != group.Key && type.PropertyGroups.All(g => g.Key != group.Key))
            {
                here.Key = group.Key;
                changed = true;
            }
        }

        if (!changed)
        {
            return type;
        }

        Attempt<ContentTypeOperationStatus> saved = await contentTypes.UpdateAsync(type, User).ConfigureAwait(false);
        return saved.Success
            ? contentTypes.Get(type.Key)!
            : throw new InvalidOperationException($"Umbraco refused the type '{payload.Alias}': {saved.Result}.");
    }

    private async Task FillAsync(ContentTypeModelBase model, ContentTypePayload payload, IContentType? existing, bool isElement)
    {
        IContentType[] compositions = payload.Compositions
            .Select(c => Find(c) ?? throw new InvalidOperationException(
                $"'{payload.Alias}' is composed of '{c.Alias}', which this site does not have. Deploy it as well."))
            .ToArray();
        await EnsureDataTypesAsync(payload).ConfigureAwait(false);

        model.Description = payload.Description;
        model.Icon = payload.Icon ?? "icon-document";
        model.AllowedAsRoot = payload.AllowedAsRoot;
        model.IsElement = isElement;
        model.VariesByCulture = Varies(payload.Variations, ContentVariation.Culture);
        model.VariesBySegment = Varies(payload.Variations, ContentVariation.Segment);
        model.ListView = payload.ListView is Guid list && await dataTypes.GetAsync(list).ConfigureAwait(false) is not null ? list : null;
        model.Compositions = compositions
            .Select(c => new Composition
            {
                Key = c.Key,
                CompositionType = existing?.ParentId == c.Id ? CompositionType.Inheritance : CompositionType.Composition,
            })
            .ToArray();
        model.Containers = payload.PropertyGroups.Select(g => ToContainer(g, payload, compositions)).ToArray();
        model.Properties = payload.PropertyGroups
            .SelectMany(g => g.Properties.Select(p => ToProperty(p, g.Key)))
            .Concat(payload.OrphanProperties.Select(p => ToProperty(p, null)))
            .ToArray();

        // Types it allows that are not here yet are left out; they can come later in the same deployment.
        model.AllowedContentTypes = payload.AllowedContentTypes is null
            ? existing?.AllowedContentTypes ?? []
            : payload.AllowedContentTypes
                .Select(Find)
                .OfType<IContentType>()
                .Select((t, index) => new ContentTypeSort(t.Key, index, t.Alias))
                .ToArray();

        await FillTemplatesAsync(model, payload).ConfigureAwait(false);
        ContentTypePayload.Cleanup? cleanup = payload.HistoryCleanup;
        model.Cleanup = cleanup is null && existing?.HistoryCleanup is { } kept
            ? new ContentTypeCleanup
            {
                PreventCleanup = kept.PreventCleanup,
                KeepAllVersionsNewerThanDays = kept.KeepAllVersionsNewerThanDays,
                KeepLatestVersionPerDayForDays = kept.KeepLatestVersionPerDayForDays,
            }
            : new ContentTypeCleanup
            {
                PreventCleanup = cleanup?.PreventCleanup ?? false,
                KeepAllVersionsNewerThanDays = cleanup?.KeepAllVersionsNewerThanDays,
                KeepLatestVersionPerDayForDays = cleanup?.KeepLatestVersionPerDayForDays,
            };

        // Umbraco 18 only.
        model.GetType()
            .GetProperty(nameof(ContentTypePayload.AllowedInLibrary), BindingFlags.Public | BindingFlags.Instance)
            ?.SetValue(model, payload.AllowedInLibrary);
    }

    private async Task FillTemplatesAsync(ContentTypeModelBase model, ContentTypePayload payload)
    {
        var allowed = new List<Guid>();
        foreach (ContentTypePayload.Reference reference in payload.AllowedTemplates)
        {
            ITemplate? template = reference.Key is Guid key ? await templates.GetAsync(key).ConfigureAwait(false) : null;
            template ??= reference.Alias is null ? null : await templates.GetAsync(reference.Alias).ConfigureAwait(false);
            if (template is not null)
            {
                allowed.Add(template.Key);
            }
        }

        ITemplate? byDefault = string.IsNullOrWhiteSpace(payload.DefaultTemplateAlias)
            ? null
            : await templates.GetAsync(payload.DefaultTemplateAlias).ConfigureAwait(false);
        model.AllowedTemplateKeys = allowed;
        model.DefaultTemplateKey = byDefault is not null && allowed.Contains(byDefault.Key) ? byDefault.Key : null;
    }

    private async Task EnsureDataTypesAsync(ContentTypePayload payload)
    {
        foreach (ContentTypePayload.Property property in PropertiesOf(payload))
        {
            if (await dataTypes.GetAsync(property.DataTypeKey).ConfigureAwait(false) is null)
            {
                throw new InvalidOperationException(
                    $"This site does not have the data type of '{payload.Alias}.{property.Alias}'. Deploy it as well.");
            }
        }
    }

    private static ContentTypePropertyContainerModel ToContainer(
        ContentTypePayload.Group group,
        ContentTypePayload payload,
        IEnumerable<IContentType> compositions)
    {
        // A group on a tab has the alias tab/group. The tab can also come from a composition.
        int slash = group.Alias.LastIndexOf('/');
        string? tab = slash > 0 ? group.Alias[..slash] : null;
        return new ContentTypePropertyContainerModel
        {
            Key = group.Key,
            Name = group.Name ?? group.Alias,
            Type = group.Type,
            SortOrder = group.SortOrder,
            ParentKey = tab is null
                ? null
                : payload.PropertyGroups.FirstOrDefault(g => Same(g.Alias, tab))?.Key
                    ?? compositions.SelectMany(c => c.CompositionPropertyGroups).FirstOrDefault(g => Same(g.Alias, tab))?.Key,
        };
    }

    private static ContentTypePropertyTypeModel ToProperty(ContentTypePayload.Property property, Guid? container) => new()
    {
        Key = property.Key,
        ContainerKey = container,
        Alias = property.Alias,
        Name = property.Name ?? property.Alias,
        Description = property.Description,
        DataTypeKey = property.DataTypeKey,
        SortOrder = property.SortOrder,
        VariesByCulture = Varies(property.Variations, ContentVariation.Culture),
        VariesBySegment = Varies(property.Variations, ContentVariation.Segment),
        Validation = new PropertyTypeValidation
        {
            Mandatory = property.Mandatory,
            MandatoryMessage = property.MandatoryMessage,
            RegularExpression = property.ValidationRegExp,
            RegularExpressionMessage = property.ValidationRegExpMessage,
        },
        Appearance = new PropertyTypeAppearance { LabelOnTop = property.LabelOnTop },
    };

    private IContentType? Find(ContentTypePayload.Reference reference) =>
        (reference.Key is Guid key ? contentTypes.Get(key) : null)
        ?? (reference.Alias is null ? null : contentTypes.Get(reference.Alias));

    private static IEnumerable<ContentTypePayload.Property> PropertiesOf(ContentTypePayload payload) =>
        payload.PropertyGroups.SelectMany(g => g.Properties).Concat(payload.OrphanProperties);

    private static bool Varies(string? variations, ContentVariation by) =>
        Enum.TryParse(variations, ignoreCase: true, out ContentVariation value) && value.HasFlag(by);

    private static bool Same(string? left, string? right) =>
        left is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static IContentType Ensure(Attempt<IContentType?, ContentTypeOperationStatus> saved, ContentTypePayload payload) =>
        saved is { Success: true, Result: not null }
            ? saved.Result
            : throw new InvalidOperationException($"Umbraco refused the type '{payload.Alias}': {saved.Status}.");
}
