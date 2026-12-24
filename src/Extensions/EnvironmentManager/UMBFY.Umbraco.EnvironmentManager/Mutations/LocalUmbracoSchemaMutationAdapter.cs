using System.Text.Json;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Snapshots;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Infrastructure.Scoping;
using UMBFY.Umbraco.EnvironmentManager.Persistence;

namespace UMBFY.Umbraco.EnvironmentManager.Mutations;

/// <summary>
/// Local Umbraco API–backed schema mutation adapter.
/// Strongly typed operations only — no arbitrary scripts or direct DB writes.
/// </summary>
public sealed class LocalUmbracoSchemaMutationAdapter : ISchemaMutationAdapter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly IContentTypeService _contentTypes;
    private readonly IDataTypeService _dataTypes;
    private readonly ITemplateService _templates;
    private readonly IDictionaryItemService _dictionary;
    private readonly ILanguageService _languages;
    private readonly IDomainService _domains;
    private readonly IShortStringHelper _shortStringHelper;
    private readonly IConfigurationEditorJsonSerializer _serializer;
    private readonly IScopeProvider _scopes;
    private readonly ILogger<LocalUmbracoSchemaMutationAdapter> _logger;

    public LocalUmbracoSchemaMutationAdapter(
        IContentTypeService contentTypes,
        IDataTypeService dataTypes,
        ITemplateService templates,
        IDictionaryItemService dictionary,
        ILanguageService languages,
        IDomainService domains,
        IShortStringHelper shortStringHelper,
        IConfigurationEditorJsonSerializer serializer,
        IScopeProvider scopes,
        ILogger<LocalUmbracoSchemaMutationAdapter> logger)
    {
        _contentTypes = Ensure.NotNull(contentTypes, nameof(contentTypes));
        _dataTypes = Ensure.NotNull(dataTypes, nameof(dataTypes));
        _templates = Ensure.NotNull(templates, nameof(templates));
        _dictionary = Ensure.NotNull(dictionary, nameof(dictionary));
        _languages = Ensure.NotNull(languages, nameof(languages));
        _domains = Ensure.NotNull(domains, nameof(domains));
        _shortStringHelper = Ensure.NotNull(shortStringHelper, nameof(shortStringHelper));
        _serializer = Ensure.NotNull(serializer, nameof(serializer));
        _scopes = Ensure.NotNull(scopes, nameof(scopes));
        _logger = Ensure.NotNull(logger, nameof(logger));
    }

    public bool Supports(SnapshotItemKind kind, PlanOperation operation) =>
        MutationSupportMatrix.IsSupported(kind, operation);

    public async Task<MutationInspectResult> InspectAsync(
        SnapshotItemKind kind,
        string identity,
        string? logicalAlias,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SnapshotItem? item = await TryMapCurrentAsync(kind, identity, logicalAlias, cancellationToken).ConfigureAwait(false);
        return item is null
            ? new MutationInspectResult(false, null, null, null)
            : new MutationInspectResult(true, item.Fingerprint, item.CanonicalData, item.StableKey);
    }

    public async Task<StepResult> CreateAsync(
        SnapshotItemKind kind,
        string identity,
        string? logicalAlias,
        string canonicalData,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MutationInspectResult existing = await InspectAsync(kind, identity, logicalAlias, cancellationToken).ConfigureAwait(false);
        if (existing.Exists)
        {
            return Fail(PlanOperation.Create, kind, identity, DeploymentFailureCode.CreatePreconditionFailed,
                "CreatePreconditionFailed: item already exists.", existing.Fingerprint, null, existing.Fingerprint);
        }

        try
        {
            switch (kind)
            {
                case SnapshotItemKind.DataType:
                    await CreateDataTypeAsync(canonicalData, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.DocumentType:
                case SnapshotItemKind.ElementType:
                    await CreateContentTypeAsync(kind, canonicalData, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.Template:
                    await CreateTemplateAsync(canonicalData, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.DictionaryItem:
                    await CreateDictionaryAsync(canonicalData, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.Language:
                    await CreateLanguageAsync(canonicalData, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.Domain:
                    return Fail(PlanOperation.Create, kind, identity, DeploymentFailureCode.CapabilityUnsupported,
                        "Domain create requires site context; not auto-created in V1 without explicit domain root binding.");
                case SnapshotItemKind.Composition:
                    return Ok(PlanOperation.Create, kind, identity, null, null, null,
                        "Composition relationship is applied by the owning content type.");
                default:
                    return Fail(PlanOperation.Create, kind, identity, DeploymentFailureCode.CapabilityUnsupported,
                        $"Unsupported create kind {kind}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ENV-09 create failed for {Kind} {Identity}", kind, identity);
            return Fail(PlanOperation.Create, kind, identity, DeploymentFailureCode.MutationFailed, ex.Message);
        }

        MutationInspectResult readBack = await InspectAsync(kind, identity, logicalAlias, cancellationToken).ConfigureAwait(false);
        if (!readBack.Exists)
        {
            return Fail(PlanOperation.Create, kind, identity, DeploymentFailureCode.ReadBackFailed, "Read-back did not observe created item.");
        }

        return Ok(PlanOperation.Create, kind, identity, null, null, readBack.Fingerprint, "Create succeeded.");
    }

    public async Task<StepResult> UpdateAsync(
        SnapshotItemKind kind,
        string identity,
        string? logicalAlias,
        string expectedFingerprint,
        string canonicalData,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MutationInspectResult before = await InspectAsync(kind, identity, logicalAlias, cancellationToken).ConfigureAwait(false);
        if (!before.Exists)
        {
            return Fail(PlanOperation.Update, kind, identity, DeploymentFailureCode.StepPreconditionFailed,
                "UpdatePreconditionFailed: target item absent.", null, expectedFingerprint, null);
        }

        if (!string.Equals(before.Fingerprint, expectedFingerprint, StringComparison.Ordinal))
        {
            return Fail(PlanOperation.Update, kind, identity, DeploymentFailureCode.StepPreconditionFailed,
                "StepPreconditionFailed: target fingerprint mismatch.", before.Fingerprint, expectedFingerprint, before.Fingerprint);
        }

        try
        {
            switch (kind)
            {
                case SnapshotItemKind.DocumentType:
                case SnapshotItemKind.ElementType:
                    await UpdateContentTypeAsync(kind, identity, logicalAlias, canonicalData, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.DataType:
                    await UpdateDataTypeAsync(identity, logicalAlias, canonicalData, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.Template:
                    await UpdateTemplateAsync(identity, logicalAlias, canonicalData, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.DictionaryItem:
                    await UpdateDictionaryAsync(identity, logicalAlias, canonicalData, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.Language:
                    await UpdateLanguageAsync(identity, logicalAlias, canonicalData, cancellationToken).ConfigureAwait(false);
                    break;
                default:
                    return Fail(PlanOperation.Update, kind, identity, DeploymentFailureCode.CapabilityUnsupported,
                        $"Unsupported update kind {kind}", before.Fingerprint, expectedFingerprint, before.Fingerprint);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ENV-09 update failed for {Kind} {Identity}", kind, identity);
            return Fail(PlanOperation.Update, kind, identity, DeploymentFailureCode.MutationFailed, ex.Message,
                before.Fingerprint, expectedFingerprint, null);
        }

        MutationInspectResult after = await InspectAsync(kind, identity, logicalAlias, cancellationToken).ConfigureAwait(false);
        if (!after.Exists)
        {
            return Fail(PlanOperation.Update, kind, identity, DeploymentFailureCode.ReadBackFailed,
                "Read-back missing after update.", before.Fingerprint, expectedFingerprint, null);
        }

        return Ok(PlanOperation.Update, kind, identity, before.Fingerprint, expectedFingerprint, after.Fingerprint, "Update succeeded.");
    }

    public async Task<StepResult> DeleteAsync(
        SnapshotItemKind kind,
        string identity,
        string? logicalAlias,
        string expectedFingerprint,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MutationInspectResult before = await InspectAsync(kind, identity, logicalAlias, cancellationToken).ConfigureAwait(false);
        if (!before.Exists)
        {
            return Fail(PlanOperation.Delete, kind, identity, DeploymentFailureCode.StepPreconditionFailed,
                "DeletePreconditionFailed: target item already absent.", null, expectedFingerprint, null);
        }

        if (!string.Equals(before.Fingerprint, expectedFingerprint, StringComparison.Ordinal))
        {
            return Fail(PlanOperation.Delete, kind, identity, DeploymentFailureCode.StepPreconditionFailed,
                "StepPreconditionFailed: target fingerprint mismatch before delete.", before.Fingerprint, expectedFingerprint, before.Fingerprint);
        }

        try
        {
            switch (kind)
            {
                case SnapshotItemKind.DocumentType:
                case SnapshotItemKind.ElementType:
                    await DeleteContentTypeAsync(identity, logicalAlias, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.DataType:
                    await DeleteDataTypeAsync(identity, logicalAlias, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.Template:
                    await DeleteTemplateAsync(identity, logicalAlias, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.DictionaryItem:
                    await DeleteDictionaryAsync(identity, logicalAlias, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.Language:
                    await DeleteLanguageAsync(identity, logicalAlias, cancellationToken).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.Composition:
                    return Fail(PlanOperation.Delete, kind, identity, DeploymentFailureCode.CapabilityUnsupported,
                        "Composition relationship delete is applied through owner DocumentType/ElementType update.",
                        before.Fingerprint, expectedFingerprint, before.Fingerprint);
                default:
                    return Fail(PlanOperation.Delete, kind, identity, DeploymentFailureCode.CapabilityUnsupported,
                        $"Unsupported delete kind {kind}", before.Fingerprint, expectedFingerprint, before.Fingerprint);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ENV-09 delete failed for {Kind} {Identity}", kind, identity);
            return Fail(PlanOperation.Delete, kind, identity, DeploymentFailureCode.MutationFailed, ex.Message,
                before.Fingerprint, expectedFingerprint, null);
        }

        MutationInspectResult after = await InspectAsync(kind, identity, logicalAlias, cancellationToken).ConfigureAwait(false);
        if (after.Exists)
        {
            return Fail(PlanOperation.Delete, kind, identity, DeploymentFailureCode.ReadBackFailed,
                "Read-back still observes item after delete.", before.Fingerprint, expectedFingerprint, after.Fingerprint);
        }

        return Ok(PlanOperation.Delete, kind, identity, before.Fingerprint, expectedFingerprint, null, "Delete succeeded.");
    }

    private async Task<SnapshotItem?> TryMapCurrentAsync(
        SnapshotItemKind kind,
        string identity,
        string? logicalAlias,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Guid? key = TryParseKey(identity);
        switch (kind)
        {
            case SnapshotItemKind.DocumentType:
            case SnapshotItemKind.ElementType:
            {
                IContentType? type = key is Guid k ? _contentTypes.Get(k) : null;
                string? aliasHint = NormalizeAlias(logicalAlias) ?? NormalizeAlias(identity);
                type ??= !string.IsNullOrWhiteSpace(aliasHint) ? _contentTypes.Get(aliasHint) : null;
                if (type is null)
                {
                    return null;
                }

                SnapshotItemKind mappedKind = type.IsElement ? SnapshotItemKind.ElementType : SnapshotItemKind.DocumentType;
                if (mappedKind != kind)
                {
                    return null;
                }

                return DocumentTypeSnapshotCollector.MapContentType(type, kind);
            }
            case SnapshotItemKind.DataType:
            {
                IDataType? dt = null;
                if (key is Guid k)
                {
                    dt = await _dataTypes.GetAsync(k).ConfigureAwait(false);
                }

                string? nameHint = NormalizeAlias(logicalAlias) ?? NormalizeAlias(identity);
                if (dt is null && !string.IsNullOrWhiteSpace(nameHint))
                {
                    IEnumerable<IDataType> all = await _dataTypes.GetAllAsync(Array.Empty<Guid>()).ConfigureAwait(false);
                    dt = all.FirstOrDefault(d => string.Equals(d.Name, nameHint, StringComparison.OrdinalIgnoreCase));
                }

                return dt is null
                    ? null
                    : SnapshotItemFactory.Create(
                        SnapshotItemKind.DataType,
                        dt.Key,
                        dt.Name ?? dt.EditorAlias,
                        new
                        {
                            key = dt.Key,
                            name = dt.Name,
                            editorAlias = dt.EditorAlias,
                            editorUiAlias = dt.EditorUiAlias,
                            databaseType = dt.DatabaseType.ToString(),
                            configuration = new Dictionary<string, object?>(StringComparer.Ordinal),
                        },
                        logicalAlias: dt.Name);
            }
            case SnapshotItemKind.Template:
            {
                ITemplate? template = key is Guid k
                    ? await _templates.GetAsync(k).ConfigureAwait(false)
                    : null;
                if (template is null && !string.IsNullOrWhiteSpace(logicalAlias))
                {
                    template = await _templates.GetAsync(logicalAlias).ConfigureAwait(false);
                }

                return template is null
                    ? null
                    : SnapshotItemFactory.Create(
                        SnapshotItemKind.Template,
                        template.Key,
                        template.Name ?? template.Alias,
                        new
                        {
                            key = template.Key,
                            alias = template.Alias,
                            name = template.Name,
                            masterTemplateAlias = template.MasterTemplateAlias,
                            isMasterTemplate = template.IsMasterTemplate,
                            content = template.Content,
                        },
                        logicalAlias: template.Alias);
            }
            case SnapshotItemKind.DictionaryItem:
            {
                IDictionaryItem? item = key is Guid k
                    ? await _dictionary.GetAsync(k).ConfigureAwait(false)
                    : null;
                if (item is null && !string.IsNullOrWhiteSpace(logicalAlias))
                {
                    item = await _dictionary.GetAsync(logicalAlias).ConfigureAwait(false);
                }

                return item is null
                    ? null
                    : SnapshotItemFactory.Create(
                        SnapshotItemKind.DictionaryItem,
                        item.Key,
                        item.ItemKey,
                        new
                        {
                            key = item.Key,
                            itemKey = item.ItemKey,
                            parentId = item.ParentId,
                            translations = item.Translations
                                .Select(t => new { isoCode = t.LanguageIsoCode, value = t.Value })
                                .ToArray(),
                        },
                        logicalAlias: item.ItemKey);
            }
            case SnapshotItemKind.Language:
            {
                ILanguage? language = null;
                if (!string.IsNullOrWhiteSpace(logicalAlias))
                {
                    language = await _languages.GetAsync(logicalAlias).ConfigureAwait(false);
                }

                if (language is null && key is Guid)
                {
                    IEnumerable<ILanguage> all = await _languages.GetAllAsync().ConfigureAwait(false);
                    language = all.FirstOrDefault(l => l.Key == key);
                }

                return language is null
                    ? null
                    : SnapshotItemFactory.Create(
                        SnapshotItemKind.Language,
                        language.Key,
                        language.IsoCode,
                        new
                        {
                            key = language.Key,
                            isoCode = language.IsoCode,
                            cultureName = language.CultureName,
                            isDefault = language.IsDefault,
                            isMandatory = language.IsMandatory,
                            fallbackIsoCode = language.FallbackIsoCode,
                        },
                        logicalAlias: language.IsoCode);
            }
            default:
                return null;
        }
    }

    private async Task CreateDataTypeAsync(string canonicalData, CancellationToken cancellationToken)
    {
        using var doc = JsonDocument.Parse(canonicalData);
        JsonElement root = doc.RootElement;
        Guid key = root.TryGetProperty("key", out JsonElement keyEl) && keyEl.TryGetGuid(out Guid g) ? g : Guid.NewGuid();
        string name = root.GetProperty("name").GetString() ?? "ENV09 DataType";
        string editorAlias = root.TryGetProperty("editorAlias", out JsonElement ed) ? ed.GetString() ?? Constants.PropertyEditors.Aliases.Label : Constants.PropertyEditors.Aliases.Label;

        IDataType? existing = await _dataTypes.GetAsync(key).ConfigureAwait(false);
        if (existing is not null)
        {
            throw new InvalidOperationException($"DataType key {key:D} already exists.");
        }

        IDataType? template = (await _dataTypes.GetByEditorAliasAsync(editorAlias).ConfigureAwait(false)).FirstOrDefault()
            ?? (await _dataTypes.GetByEditorAliasAsync(Constants.PropertyEditors.Aliases.Label).ConfigureAwait(false)).FirstOrDefault()
            ?? throw new InvalidOperationException($"No editor template for '{editorAlias}'.");

        var dataType = new DataType(template.Editor, _serializer, Constants.System.Root)
        {
            Key = key,
            Name = name,
            DatabaseType = template.DatabaseType,
        };
        Attempt<IDataType, DataTypeOperationStatus> create =
            await _scopes.WriteAsync(() => _dataTypes.CreateAsync(dataType, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!create.Success)
        {
            throw new InvalidOperationException($"DataType CreateAsync failed: {create.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task UpdateDataTypeAsync(string identity, string? logicalAlias, string canonicalData, CancellationToken cancellationToken)
    {
        Guid? key = TryParseKey(identity);
        IDataType? dataType = key is Guid k ? await _dataTypes.GetAsync(k).ConfigureAwait(false) : null;
        if (dataType is null && !string.IsNullOrWhiteSpace(logicalAlias))
        {
            IEnumerable<IDataType> all = await _dataTypes.GetAllAsync(Array.Empty<Guid>()).ConfigureAwait(false);
            dataType = all.FirstOrDefault(d => string.Equals(d.Name, logicalAlias, StringComparison.OrdinalIgnoreCase));
        }

        if (dataType is null)
        {
            throw new InvalidOperationException("DataType not found for update.");
        }

        using var doc = JsonDocument.Parse(canonicalData);
        if (doc.RootElement.TryGetProperty("name", out JsonElement nameEl))
        {
            dataType.Name = nameEl.GetString() ?? dataType.Name;
        }

        Attempt<IDataType, DataTypeOperationStatus> update =
            await _scopes.WriteAsync(() => _dataTypes.UpdateAsync(dataType, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!update.Success)
        {
            throw new InvalidOperationException($"DataType UpdateAsync failed: {update.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task DeleteDataTypeAsync(string identity, string? logicalAlias, CancellationToken cancellationToken)
    {
        Guid? key = TryParseKey(identity);
        IDataType? dataType = key is Guid k ? await _dataTypes.GetAsync(k).ConfigureAwait(false) : null;
        if (dataType is null && !string.IsNullOrWhiteSpace(logicalAlias))
        {
            IEnumerable<IDataType> all = await _dataTypes.GetAllAsync(Array.Empty<Guid>()).ConfigureAwait(false);
            dataType = all.FirstOrDefault(d => string.Equals(d.Name, logicalAlias, StringComparison.OrdinalIgnoreCase));
        }

        if (dataType is null)
        {
            return;
        }

        Attempt<IDataType?, DataTypeOperationStatus> delete =
            await _scopes.WriteAsync(() => _dataTypes.DeleteAsync(dataType.Key, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!delete.Success)
        {
            throw new InvalidOperationException($"DataType DeleteAsync failed: {delete.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task CreateContentTypeAsync(SnapshotItemKind kind, string canonicalData, CancellationToken cancellationToken)
    {
        using var doc = JsonDocument.Parse(canonicalData);
        JsonElement root = doc.RootElement;
        Guid key = root.TryGetProperty("key", out JsonElement keyEl) && keyEl.TryGetGuid(out Guid g) ? g : Guid.NewGuid();
        string alias = root.GetProperty("alias").GetString() ?? throw new InvalidOperationException("alias required");
        string name = root.TryGetProperty("name", out JsonElement nameEl) ? nameEl.GetString() ?? alias : alias;
        bool isElement = kind == SnapshotItemKind.ElementType
                         || (root.TryGetProperty("isElement", out JsonElement el) && el.GetBoolean());

        if (_contentTypes.Get(key) is not null || _contentTypes.Get(alias) is not null)
        {
            throw new InvalidOperationException($"ContentType '{alias}' already exists.");
        }

        var contentType = new ContentType(_shortStringHelper, Constants.System.Root)
        {
            Key = key,
            Alias = alias,
            Name = name,
            Description = root.TryGetProperty("description", out JsonElement descriptionEl) && descriptionEl.ValueKind == JsonValueKind.String
                ? descriptionEl.GetString()
                : null,
            IsElement = isElement,
            AllowedAsRoot = root.TryGetProperty("allowedAsRoot", out JsonElement rootEl) && rootEl.ValueKind == JsonValueKind.True,
            Icon = root.TryGetProperty("icon", out JsonElement iconEl) ? iconEl.GetString() ?? "icon-document" : "icon-document",
        };
        if (root.TryGetProperty("variations", out JsonElement variationsEl)
            && Enum.TryParse(variationsEl.GetString(), ignoreCase: true, out ContentVariation variations))
        {
            contentType.Variations = variations;
        }

        if (root.TryGetProperty("propertyGroups", out JsonElement groups) && groups.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement group in groups.EnumerateArray())
            {
                string groupAlias = group.TryGetProperty("alias", out JsonElement ga) ? ga.GetString() ?? "content" : "content";
                string groupName = group.TryGetProperty("name", out JsonElement gn) ? gn.GetString() ?? groupAlias : groupAlias;
                if (!group.TryGetProperty("properties", out JsonElement props) || props.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (JsonElement prop in props.EnumerateArray())
                {
                    string propAlias = prop.GetProperty("alias").GetString() ?? throw new InvalidOperationException("property alias");
                    Guid? dataTypeKey = prop.TryGetProperty("dataTypeKey", out JsonElement dtk) && dtk.TryGetGuid(out Guid dtkGuid)
                        ? dtkGuid
                        : null;
                    IDataType? dataType = dataTypeKey is Guid dk
                        ? await _dataTypes.GetAsync(dk).ConfigureAwait(false)
                        : null;
                    dataType ??= (await _dataTypes.GetByEditorAliasAsync(Constants.PropertyEditors.Aliases.TextBox).ConfigureAwait(false))
                        .FirstOrDefault();
                    if (dataType is null)
                    {
                        throw new InvalidOperationException($"Unable to resolve data type for property '{propAlias}'.");
                    }

                    var propertyType = new PropertyType(_shortStringHelper, dataType, propAlias)
                    {
                        Name = prop.TryGetProperty("name", out JsonElement pn) ? pn.GetString() ?? propAlias : propAlias,
                        Description = prop.TryGetProperty("description", out JsonElement pd) && pd.ValueKind == JsonValueKind.String
                            ? pd.GetString()
                            : null,
                        Mandatory = prop.TryGetProperty("mandatory", out JsonElement man) && man.GetBoolean(),
                        MandatoryMessage = prop.TryGetProperty("mandatoryMessage", out JsonElement mm) && mm.ValueKind == JsonValueKind.String
                            ? mm.GetString()
                            : null,
                        SortOrder = prop.TryGetProperty("sortOrder", out JsonElement sortEl) && sortEl.TryGetInt32(out int sort) ? sort : 0,
                    };
                    if (prop.TryGetProperty("key", out JsonElement propKeyEl) && propKeyEl.TryGetGuid(out Guid propKey))
                    {
                        propertyType.Key = propKey;
                    }

                    contentType.AddPropertyType(propertyType, groupAlias, groupName);
                }

                PropertyGroup? createdGroup = contentType.PropertyGroups.FirstOrDefault(g =>
                    string.Equals(g.Alias, groupAlias, StringComparison.Ordinal));
                if (createdGroup is not null
                    && group.TryGetProperty("key", out JsonElement groupKeyEl)
                    && groupKeyEl.TryGetGuid(out Guid groupKey))
                {
                    createdGroup.Key = groupKey;
                }
            }
        }

        if (root.TryGetProperty("compositions", out JsonElement compositions) && compositions.ValueKind == JsonValueKind.Array)
        {
            var compositionTypes = new List<IContentTypeComposition>();
            foreach (JsonElement c in compositions.EnumerateArray())
            {
                Guid? ck = c.TryGetProperty("key", out JsonElement ckEl) && ckEl.TryGetGuid(out Guid ckg) ? ckg : null;
                string? ca = c.TryGetProperty("alias", out JsonElement caEl) ? caEl.GetString() : null;
                IContentType? composition = ck is Guid id ? _contentTypes.Get(id) : null;
                composition ??= !string.IsNullOrWhiteSpace(ca) ? _contentTypes.Get(ca) : null;
                if (composition is not null)
                {
                    compositionTypes.Add(composition);
                }
            }

            if (compositionTypes.Count > 0)
            {
                contentType.ContentTypeComposition = compositionTypes;
            }
        }

        if (root.TryGetProperty("allowedTemplates", out JsonElement templates) && templates.ValueKind == JsonValueKind.Array)
        {
            var allowed = new List<ITemplate>();
            foreach (JsonElement templateElement in templates.EnumerateArray())
            {
                ITemplate? template = null;
                if (templateElement.TryGetProperty("key", out JsonElement templateKeyEl)
                    && templateKeyEl.TryGetGuid(out Guid templateKey))
                {
                    template = await _templates.GetAsync(templateKey).ConfigureAwait(false);
                }

                if (template is null
                    && templateElement.TryGetProperty("alias", out JsonElement templateAliasEl)
                    && templateAliasEl.GetString() is string templateAlias)
                {
                    template = await _templates.GetAsync(templateAlias).ConfigureAwait(false);
                }

                if (template is not null)
                {
                    allowed.Add(template);
                }
            }

            contentType.AllowedTemplates = allowed;
        }

        if (root.TryGetProperty("defaultTemplateAlias", out JsonElement defaultTemplateEl)
            && defaultTemplateEl.GetString() is string defaultTemplateAlias)
        {
            ITemplate? defaultTemplate = await _templates.GetAsync(defaultTemplateAlias).ConfigureAwait(false);
            if (defaultTemplate is not null)
            {
                contentType.SetDefaultTemplate(defaultTemplate);
            }
        }

        Attempt<ContentTypeOperationStatus> create =
            await _scopes.WriteAsync(() => _contentTypes.CreateAsync(contentType, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!create.Success)
        {
            throw new InvalidOperationException($"ContentType CreateAsync failed: {create.Result}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task UpdateContentTypeAsync(
        SnapshotItemKind kind,
        string identity,
        string? logicalAlias,
        string canonicalData,
        CancellationToken cancellationToken)
    {
        Guid? key = TryParseKey(identity);
        IContentType? contentType = key is Guid k ? _contentTypes.Get(k) : null;
        contentType ??= !string.IsNullOrWhiteSpace(logicalAlias) ? _contentTypes.Get(logicalAlias) : null;
        if (contentType is null)
        {
            throw new InvalidOperationException("ContentType not found for update.");
        }

        using var doc = JsonDocument.Parse(canonicalData);
        JsonElement root = doc.RootElement;
        if (root.TryGetProperty("name", out JsonElement nameEl))
        {
            contentType.Name = nameEl.GetString() ?? contentType.Name;
        }

        void ApplyProps(JsonElement props)
        {
            foreach (JsonElement prop in props.EnumerateArray())
            {
                string? alias = prop.TryGetProperty("alias", out JsonElement a) ? a.GetString() : null;
                if (string.IsNullOrWhiteSpace(alias))
                {
                    continue;
                }

                IPropertyType? property = contentType.PropertyTypes.FirstOrDefault(p =>
                    string.Equals(p.Alias, alias, StringComparison.Ordinal));
                if (property is null)
                {
                    continue;
                }

                if (prop.TryGetProperty("mandatory", out JsonElement man))
                {
                    property.Mandatory = man.GetBoolean();
                }

                if (prop.TryGetProperty("mandatoryMessage", out JsonElement mm))
                {
                    property.MandatoryMessage = mm.ValueKind == JsonValueKind.String ? mm.GetString() : null;
                }

                if (prop.TryGetProperty("name", out JsonElement pn) && pn.GetString() is string propName)
                {
                    property.Name = propName;
                }

                if (prop.TryGetProperty("key", out JsonElement propKeyEl)
                    && propKeyEl.TryGetGuid(out Guid propKey)
                    && property.Key != propKey)
                {
                    property.Key = propKey;
                }
            }
        }

        if (root.TryGetProperty("propertyGroups", out JsonElement groups) && groups.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement group in groups.EnumerateArray())
            {
                if (group.TryGetProperty("alias", out JsonElement groupAliasEl)
                    && groupAliasEl.GetString() is string groupAlias
                    && group.TryGetProperty("key", out JsonElement groupKeyEl)
                    && groupKeyEl.TryGetGuid(out Guid groupKey))
                {
                    PropertyGroup? existingGroup = contentType.PropertyGroups.FirstOrDefault(g =>
                        string.Equals(g.Alias, groupAlias, StringComparison.Ordinal));
                    if (existingGroup is not null && existingGroup.Key != groupKey)
                    {
                        existingGroup.Key = groupKey;
                    }
                }

                if (group.TryGetProperty("properties", out JsonElement props) && props.ValueKind == JsonValueKind.Array)
                {
                    ApplyProps(props);
                }
            }
        }

        if (root.TryGetProperty("orphanProperties", out JsonElement orphans) && orphans.ValueKind == JsonValueKind.Array)
        {
            ApplyProps(orphans);
        }

        Attempt<ContentTypeOperationStatus> update =
            await _scopes.WriteAsync(() => _contentTypes.UpdateAsync(contentType, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!update.Success)
        {
            throw new InvalidOperationException($"ContentType UpdateAsync failed: {update.Result}");
        }

        cancellationToken.ThrowIfCancellationRequested();
        _ = kind;
    }

    private async Task DeleteContentTypeAsync(string identity, string? logicalAlias, CancellationToken cancellationToken)
    {
        Guid? key = TryParseKey(identity);
        IContentType? contentType = key is Guid k ? _contentTypes.Get(k) : null;
        contentType ??= !string.IsNullOrWhiteSpace(logicalAlias) ? _contentTypes.Get(logicalAlias) : null;
        if (contentType is null)
        {
            return;
        }

        ContentTypeOperationStatus delete =
            await _scopes.WriteAsync(() => _contentTypes.DeleteAsync(contentType.Key, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (delete != ContentTypeOperationStatus.Success)
        {
            throw new InvalidOperationException($"ContentType DeleteAsync failed: {delete}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task CreateTemplateAsync(string canonicalData, CancellationToken cancellationToken)
    {
        using var doc = JsonDocument.Parse(canonicalData);
        JsonElement root = doc.RootElement;
        Guid key = root.TryGetProperty("key", out JsonElement keyEl) && keyEl.TryGetGuid(out Guid g) ? g : Guid.NewGuid();
        string alias = root.GetProperty("alias").GetString() ?? throw new InvalidOperationException("alias required");
        string name = root.TryGetProperty("name", out JsonElement nameEl) ? nameEl.GetString() ?? alias : alias;
        string content = root.TryGetProperty("content", out JsonElement contentEl) ? contentEl.GetString() ?? "@{}" : "@{}";

        Attempt<ITemplate, TemplateOperationStatus> create =
            await _scopes.WriteAsync(() => _templates.CreateAsync(name, alias, content, Constants.Security.SuperUserKey, key)).ConfigureAwait(false);
        if (!create.Success)
        {
            throw new InvalidOperationException($"Template CreateAsync failed: {create.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task UpdateTemplateAsync(string identity, string? logicalAlias, string canonicalData, CancellationToken cancellationToken)
    {
        Guid? key = TryParseKey(identity);
        ITemplate? template = key is Guid k ? await _templates.GetAsync(k).ConfigureAwait(false) : null;
        template ??= !string.IsNullOrWhiteSpace(logicalAlias) ? await _templates.GetAsync(logicalAlias).ConfigureAwait(false) : null;
        if (template is null)
        {
            throw new InvalidOperationException("Template not found for update.");
        }

        using var doc = JsonDocument.Parse(canonicalData);
        if (doc.RootElement.TryGetProperty("name", out JsonElement nameEl))
        {
            template.Name = nameEl.GetString() ?? template.Name;
        }

        if (doc.RootElement.TryGetProperty("content", out JsonElement contentEl))
        {
            template.Content = contentEl.GetString() ?? template.Content;
        }

        Attempt<ITemplate, TemplateOperationStatus> update =
            await _scopes.WriteAsync(() => _templates.UpdateAsync(template, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!update.Success)
        {
            throw new InvalidOperationException($"Template UpdateAsync failed: {update.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task DeleteTemplateAsync(string identity, string? logicalAlias, CancellationToken cancellationToken)
    {
        Guid? key = TryParseKey(identity);
        ITemplate? template = key is Guid k ? await _templates.GetAsync(k).ConfigureAwait(false) : null;
        template ??= !string.IsNullOrWhiteSpace(logicalAlias) ? await _templates.GetAsync(logicalAlias).ConfigureAwait(false) : null;
        if (template is null)
        {
            return;
        }

        Attempt<ITemplate?, TemplateOperationStatus> delete =
            await _scopes.WriteAsync(() => _templates.DeleteAsync(template.Alias, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!delete.Success)
        {
            throw new InvalidOperationException($"Template DeleteAsync failed: {delete.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task CreateDictionaryAsync(string canonicalData, CancellationToken cancellationToken)
    {
        using var doc = JsonDocument.Parse(canonicalData);
        JsonElement root = doc.RootElement;
        Guid key = root.TryGetProperty("key", out JsonElement keyEl) && keyEl.TryGetGuid(out Guid g) ? g : Guid.NewGuid();
        string itemKey = root.TryGetProperty("itemKey", out JsonElement ik)
            ? ik.GetString() ?? throw new InvalidOperationException("itemKey")
            : root.GetProperty("name").GetString() ?? throw new InvalidOperationException("name");

        var item = new DictionaryItem(itemKey) { Key = key };
        item.Translations = await ReadDictionaryTranslationsAsync(root).ConfigureAwait(false);

        Attempt<IDictionaryItem, DictionaryItemOperationStatus> create =
            await _scopes.WriteAsync(() => _dictionary.CreateAsync(item, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!create.Success)
        {
            throw new InvalidOperationException($"Dictionary CreateAsync failed: {create.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task UpdateDictionaryAsync(string identity, string? logicalAlias, string canonicalData, CancellationToken cancellationToken)
    {
        Guid? key = TryParseKey(identity);
        IDictionaryItem? item = key is Guid k ? await _dictionary.GetAsync(k).ConfigureAwait(false) : null;
        item ??= !string.IsNullOrWhiteSpace(logicalAlias) ? await _dictionary.GetAsync(logicalAlias).ConfigureAwait(false) : null;
        if (item is null)
        {
            throw new InvalidOperationException("Dictionary item not found.");
        }

        using (var doc = JsonDocument.Parse(canonicalData))
        {
            item.Translations = await ReadDictionaryTranslationsAsync(doc.RootElement).ConfigureAwait(false);
        }

        Attempt<IDictionaryItem, DictionaryItemOperationStatus> update =
            await _scopes.WriteAsync(() => _dictionary.UpdateAsync(item, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!update.Success)
        {
            throw new InvalidOperationException($"Dictionary UpdateAsync failed: {update.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task<IReadOnlyList<IDictionaryTranslation>> ReadDictionaryTranslationsAsync(JsonElement root)
    {
        if (!root.TryGetProperty("translations", out JsonElement translations) || translations.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<IDictionaryTranslation>();
        foreach (JsonElement translation in translations.EnumerateArray())
        {
            string? isoCode = translation.TryGetProperty("isoCode", out JsonElement isoEl) ? isoEl.GetString() : null;
            string value = translation.TryGetProperty("value", out JsonElement valueEl) && valueEl.ValueKind == JsonValueKind.String
                ? valueEl.GetString() ?? string.Empty
                : string.Empty;
            if (string.IsNullOrWhiteSpace(isoCode))
            {
                continue;
            }

            ILanguage? language = await _languages.GetAsync(isoCode).ConfigureAwait(false);
            if (language is null)
            {
                continue;
            }

            result.Add(new DictionaryTranslation(language, value));
        }

        return result;
    }

    private async Task DeleteDictionaryAsync(string identity, string? logicalAlias, CancellationToken cancellationToken)
    {
        Guid? key = TryParseKey(identity);
        IDictionaryItem? item = key is Guid k ? await _dictionary.GetAsync(k).ConfigureAwait(false) : null;
        item ??= !string.IsNullOrWhiteSpace(logicalAlias) ? await _dictionary.GetAsync(logicalAlias).ConfigureAwait(false) : null;
        if (item is null)
        {
            return;
        }

        Attempt<IDictionaryItem?, DictionaryItemOperationStatus> delete =
            await _scopes.WriteAsync(() => _dictionary.DeleteAsync(item.Key, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!delete.Success)
        {
            throw new InvalidOperationException($"Dictionary DeleteAsync failed: {delete.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task CreateLanguageAsync(string canonicalData, CancellationToken cancellationToken)
    {
        using var doc = JsonDocument.Parse(canonicalData);
        JsonElement root = doc.RootElement;
        string iso = root.TryGetProperty("isoCode", out JsonElement isoEl)
            ? isoEl.GetString() ?? throw new InvalidOperationException("isoCode")
            : throw new InvalidOperationException("isoCode");
        string cultureName = root.TryGetProperty("cultureName", out JsonElement cultureEl) && cultureEl.ValueKind == JsonValueKind.String
            ? cultureEl.GetString() ?? iso
            : iso;
        var language = new Language(iso, cultureName);
        if (root.TryGetProperty("key", out JsonElement keyEl) && keyEl.TryGetGuid(out Guid key))
        {
            language.Key = key;
        }

        if (root.TryGetProperty("isDefault", out JsonElement defaultEl) && defaultEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            language.IsDefault = defaultEl.GetBoolean();
        }

        if (root.TryGetProperty("isMandatory", out JsonElement mandatoryEl) && mandatoryEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            language.IsMandatory = mandatoryEl.GetBoolean();
        }

        if (root.TryGetProperty("fallbackIsoCode", out JsonElement fallbackEl) && fallbackEl.ValueKind == JsonValueKind.String)
        {
            language.FallbackIsoCode = fallbackEl.GetString();
        }

        Attempt<ILanguage, LanguageOperationStatus> create =
            await _scopes.WriteAsync(() => _languages.CreateAsync(language, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!create.Success)
        {
            throw new InvalidOperationException($"Language CreateAsync failed: {create.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task UpdateLanguageAsync(string identity, string? logicalAlias, string canonicalData, CancellationToken cancellationToken)
    {
        string iso = logicalAlias ?? identity;
        ILanguage? language = await _languages.GetAsync(iso).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Language not found.");
        Attempt<ILanguage, LanguageOperationStatus> update =
            await _scopes.WriteAsync(() => _languages.UpdateAsync(language, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!update.Success)
        {
            throw new InvalidOperationException($"Language UpdateAsync failed: {update.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
        _ = canonicalData;
    }

    private async Task DeleteLanguageAsync(string identity, string? logicalAlias, CancellationToken cancellationToken)
    {
        string iso = logicalAlias ?? identity;
        ILanguage? language = await _languages.GetAsync(iso).ConfigureAwait(false);
        if (language is null)
        {
            return;
        }

        Attempt<ILanguage?, LanguageOperationStatus> delete =
            await _scopes.WriteAsync(() => _languages.DeleteAsync(language.IsoCode, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!delete.Success)
        {
            throw new InvalidOperationException($"Language DeleteAsync failed: {delete.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private static Guid? TryParseKey(string identity)
    {
        if (string.IsNullOrWhiteSpace(identity))
        {
            return null;
        }

        int idx = identity.LastIndexOf(':');
        string candidate = idx >= 0 ? identity[(idx + 1)..] : identity;
        return Guid.TryParse(candidate, out Guid key) ? key : null;
    }

    /// <summary>Strips optional <c>kind:</c> prefix from logical identities.</summary>
    private static string? NormalizeAlias(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        int idx = value.IndexOf(':');
        string candidate = idx >= 0 ? value[(idx + 1)..] : value;
        return string.IsNullOrWhiteSpace(candidate) || Guid.TryParse(candidate, out _)
            ? null
            : candidate.Trim();
    }

    private static StepResult Ok(
        PlanOperation operation,
        SnapshotItemKind kind,
        string identity,
        string? before,
        string? expected,
        string? observed,
        string message) =>
        new(true, operation, kind, identity, before, expected, observed, message);

    private static StepResult Fail(
        PlanOperation operation,
        SnapshotItemKind kind,
        string identity,
        DeploymentFailureCode code,
        string message,
        string? before = null,
        string? expected = null,
        string? observed = null) =>
        new(false, operation, kind, identity, before, expected, observed, message, code);
}
