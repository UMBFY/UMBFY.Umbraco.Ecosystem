using System.Text.Json;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.EnvironmentManager.Snapshots;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Infrastructure.Scoping;
using UMBFY.Umbraco.EnvironmentManager.Persistence;

namespace UMBFY.Umbraco.EnvironmentManager.Mutations;

/// <summary>
/// Local Umbraco API–backed schema mutation adapter.
/// Strongly typed operations only — no arbitrary scripts or direct DB writes.
/// </summary>
public sealed class LocalUmbracoSchemaMutationAdapter : ISchemaMutationAdapter
{
    private readonly IContentTypeService _contentTypes;
    private readonly IDataTypeService _dataTypes;
    private readonly ITemplateService _templates;
    private readonly IDictionaryItemService _dictionary;
    private readonly ILanguageService _languages;
    private readonly ISensitiveConfigurationFilter _sensitive;
    private readonly LocalSchemaMutations _schema;
    private readonly IScopeProvider _scopes;
    private readonly ContentSnapshotReader _contentReader;
    private readonly LocalContentMutations _content;
    private readonly ILogger<LocalUmbracoSchemaMutationAdapter> _logger;

    public LocalUmbracoSchemaMutationAdapter(
        IContentTypeService contentTypes,
        IDataTypeService dataTypes,
        ITemplateService templates,
        IDictionaryItemService dictionary,
        ILanguageService languages,
        ISensitiveConfigurationFilter sensitive,
        LocalSchemaMutations schema,
        IScopeProvider scopes,
        ContentSnapshotReader contentReader,
        LocalContentMutations content,
        ILogger<LocalUmbracoSchemaMutationAdapter> logger)
    {
        _contentTypes = Ensure.NotNull(contentTypes, nameof(contentTypes));
        _dataTypes = Ensure.NotNull(dataTypes, nameof(dataTypes));
        _templates = Ensure.NotNull(templates, nameof(templates));
        _dictionary = Ensure.NotNull(dictionary, nameof(dictionary));
        _languages = Ensure.NotNull(languages, nameof(languages));
        _sensitive = Ensure.NotNull(sensitive, nameof(sensitive));
        _schema = Ensure.NotNull(schema, nameof(schema));
        _scopes = Ensure.NotNull(scopes, nameof(scopes));
        _contentReader = Ensure.NotNull(contentReader, nameof(contentReader));
        _content = Ensure.NotNull(content, nameof(content));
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
                    await _schema.ApplyDataTypeAsync(null, canonicalData).ConfigureAwait(false);
                    break;
                case SnapshotItemKind.DocumentType:
                case SnapshotItemKind.ElementType:
                    await _schema
                        .ApplyContentTypeAsync(null, canonicalData, kind == SnapshotItemKind.ElementType)
                        .ConfigureAwait(false);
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
                case SnapshotItemKind.Content:
                case SnapshotItemKind.Media:
                    await _content.ApplyAsync(kind, canonicalData).ConfigureAwait(false);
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
                    await _schema
                        .ApplyContentTypeAsync(
                            FindContentType(identity, logicalAlias),
                            canonicalData,
                            kind == SnapshotItemKind.ElementType)
                        .ConfigureAwait(false);
                    break;
                case SnapshotItemKind.DataType:
                    await _schema
                        .ApplyDataTypeAsync(
                            await FindDataTypeAsync(identity, logicalAlias).ConfigureAwait(false),
                            canonicalData)
                        .ConfigureAwait(false);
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
                case SnapshotItemKind.Content:
                case SnapshotItemKind.Media:
                    await _content.ApplyAsync(kind, canonicalData).ConfigureAwait(false);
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
                case SnapshotItemKind.Content:
                case SnapshotItemKind.Media:
                    _content.Delete(kind, TryParseKey(identity) ?? throw new InvalidOperationException("The item has no key."));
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
            case SnapshotItemKind.Content:
                return key is Guid document ? await _contentReader.ReadDocumentAsync(document).ConfigureAwait(false) : null;
            case SnapshotItemKind.Media:
                return key is Guid media ? _contentReader.ReadMedia(media) : null;
            case SnapshotItemKind.DocumentType:
            case SnapshotItemKind.ElementType:
                return FindContentType(identity, logicalAlias) is { } type && type.IsElement == (kind == SnapshotItemKind.ElementType)
                    ? DocumentTypeSnapshotCollector.MapContentType(type, kind)
                    : null;
            case SnapshotItemKind.DataType:
                return await FindDataTypeAsync(identity, logicalAlias).ConfigureAwait(false) is { } dataType
                    ? DataTypeSnapshotCollector.Map(dataType, _sensitive)
                    : null;
            case SnapshotItemKind.Template:
            {
                ITemplate? template = key is Guid k
                    ? await _templates.GetAsync(k).ConfigureAwait(false)
                    : null;
                if (template is null && !string.IsNullOrWhiteSpace(logicalAlias))
                {
                    template = await _templates.GetAsync(logicalAlias).ConfigureAwait(false);
                }

                return template is null ? null : TemplateSnapshotCollector.Map(template);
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
                    : DictionarySnapshotCollector.Map(
                        item,
                        item.ParentId is Guid parent
                            ? SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DictionaryItem, parent)
                            : null);
            }
            case SnapshotItemKind.Language:
                return await FindLanguageAsync(identity, logicalAlias).ConfigureAwait(false) is { } language
                    ? LanguageSnapshotCollector.Map(language)
                    : null;
            default:
                return null;
        }
    }

    private async Task DeleteDataTypeAsync(string identity, string? logicalAlias, CancellationToken cancellationToken)
    {
        IDataType? dataType = await FindDataTypeAsync(identity, logicalAlias).ConfigureAwait(false);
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

    private async Task DeleteContentTypeAsync(string identity, string? logicalAlias, CancellationToken cancellationToken)
    {
        IContentType? contentType = FindContentType(identity, logicalAlias);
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

        var item = new DictionaryItem(await FindDictionaryParentAsync(root).ConfigureAwait(false), itemKey) { Key = key };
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
            if (doc.RootElement.TryGetProperty("itemKey", out JsonElement itemKey) && itemKey.GetString() is { Length: > 0 } renamed)
            {
                item.ItemKey = renamed;
            }

            Guid? parent = await FindDictionaryParentAsync(doc.RootElement).ConfigureAwait(false);
            if (item.ParentId != parent)
            {
                Attempt<IDictionaryItem, DictionaryItemOperationStatus> move = await _scopes
                    .WriteAsync(() => _dictionary.MoveAsync(item, parent, Constants.Security.SuperUserKey))
                    .ConfigureAwait(false);
                if (!move.Success)
                {
                    throw new InvalidOperationException($"Dictionary MoveAsync failed: {move.Status}");
                }

                item = move.Result;
            }
        }

        Attempt<IDictionaryItem, DictionaryItemOperationStatus> update =
            await _scopes.WriteAsync(() => _dictionary.UpdateAsync(item, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!update.Success)
        {
            throw new InvalidOperationException($"Dictionary UpdateAsync failed: {update.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task<Guid?> FindDictionaryParentAsync(JsonElement root)
    {
        if (!root.TryGetProperty("parentId", out JsonElement value) || value.ValueKind != JsonValueKind.String || !value.TryGetGuid(out Guid parent))
        {
            return null;
        }

        return await _dictionary.GetAsync(parent).ConfigureAwait(false) is not null
            ? parent
            : throw new InvalidOperationException("The dictionary item it belongs under is not on this site. Deploy that as well.");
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
        string iso = root.GetProperty("isoCode").GetString() ?? throw new InvalidOperationException("isoCode");
        var language = new Language(iso, iso);
        Fill(language, root);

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
        ILanguage language = await FindLanguageAsync(identity, logicalAlias).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Language not found.");
        using (var doc = JsonDocument.Parse(canonicalData))
        {
            Fill(language, doc.RootElement);
        }

        Attempt<ILanguage, LanguageOperationStatus> update =
            await _scopes.WriteAsync(() => _languages.UpdateAsync(language, Constants.Security.SuperUserKey)).ConfigureAwait(false);
        if (!update.Success)
        {
            throw new InvalidOperationException($"Language UpdateAsync failed: {update.Status}");
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    private static void Fill(ILanguage language, JsonElement root)
    {
        if (root.TryGetProperty("cultureName", out JsonElement name) && name.GetString() is { Length: > 0 } cultureName)
        {
            language.CultureName = cultureName;
        }

        language.IsDefault = root.TryGetProperty("isDefault", out JsonElement isDefault) && isDefault.ValueKind == JsonValueKind.True;
        language.IsMandatory = root.TryGetProperty("isMandatory", out JsonElement mandatory) && mandatory.ValueKind == JsonValueKind.True;
        language.FallbackIsoCode = root.TryGetProperty("fallbackIsoCode", out JsonElement fallback) ? fallback.GetString() : null;
    }

    private async Task DeleteLanguageAsync(string identity, string? logicalAlias, CancellationToken cancellationToken)
    {
        ILanguage? language = await FindLanguageAsync(identity, logicalAlias).ConfigureAwait(false);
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

    private IContentType? FindContentType(string identity, string? logicalAlias)
    {
        string? alias = NormalizeAlias(logicalAlias) ?? NormalizeAlias(identity);
        return (TryParseKey(identity) is Guid key ? _contentTypes.Get(key) : null)
            ?? (alias is null ? null : _contentTypes.Get(alias));
    }

    private async Task<IDataType?> FindDataTypeAsync(string identity, string? logicalAlias)
    {
        if (TryParseKey(identity) is Guid key && await _dataTypes.GetAsync(key).ConfigureAwait(false) is { } byKey)
        {
            return byKey;
        }

        string? name = NormalizeAlias(logicalAlias) ?? NormalizeAlias(identity);
        return name is null
            ? null
            : (await _dataTypes.GetAllAsync(Array.Empty<Guid>()).ConfigureAwait(false))
                .FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<ILanguage?> FindLanguageAsync(string identity, string? logicalAlias)
    {
        Guid? key = TryParseKey(identity);
        string? iso = NormalizeAlias(logicalAlias) ?? NormalizeAlias(identity);
        return (await _languages.GetAllAsync().ConfigureAwait(false)).FirstOrDefault(l =>
            string.Equals(l.IsoCode, iso, StringComparison.OrdinalIgnoreCase)
            || LanguageSnapshotCollector.StableLanguageKey(l.IsoCode) == key);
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
