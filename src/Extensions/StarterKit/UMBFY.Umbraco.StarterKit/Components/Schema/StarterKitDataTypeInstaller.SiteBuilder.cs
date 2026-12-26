using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Site Builder data type helpers: dropdowns that can be reconciled (package-owned item lists),
/// string-backed custom editors, and Block Grid configuration reconciliation.
/// </summary>
public interface IStarterKitSiteBuilderDataTypes
{
    Task<IDataType> EnsureDropdownAsync(
        Guid key,
        string name,
        Guid folderKey,
        IReadOnlyList<string> items,
        string? editorUiAlias,
        bool reconcile,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default,
        string? visual = null);

    Task<IDataType> EnsureStringEditorAsync(
        Guid key,
        string name,
        Guid folderKey,
        string editorUiAlias,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default);

    Task<IDataType> EnsureDateAsync(
        Guid key,
        string name,
        Guid folderKey,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default);

    Task<IDataType> ReplaceConfigurationAsync(
        IDataType dataType,
        IDictionary<string, object> configuration,
        List<string> created,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Ensures a data type for a core property editor with package-owned configuration values
    /// (the listed keys are reconciled; any other configuration an admin added is kept).
    /// </summary>
    /// <summary>
    /// SK-08.12: gives the Block List block of <paramref name="contentElementTypeKey"/> a settings element type when it
    /// has none (an existing settings type chosen by a site is kept). Idempotent.
    /// </summary>
    Task<IDataType?> EnsureBlockSettingsAsync(
        Guid dataTypeKey,
        Guid contentElementTypeKey,
        Guid settingsElementTypeKey,
        List<string> created,
        CancellationToken cancellationToken = default);

    Task<IDataType> EnsureConfiguredEditorAsync(
        Guid key,
        string name,
        string editorAlias,
        string editorUiAlias,
        Guid folderKey,
        ValueStorageType storageType,
        IReadOnlyDictionary<string, object> configuration,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default);
}

public sealed partial class StarterKitDataTypeInstaller : IStarterKitSiteBuilderDataTypes
{
    public async Task<IDataType> EnsureDropdownAsync(
        Guid key,
        string name,
        Guid folderKey,
        IReadOnlyList<string> items,
        string? editorUiAlias,
        bool reconcile,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default,
        string? visual = null)
    {
        string schemaAlias = visual == "section-surface-colours"
            ? PropertyEditors.SectionSurfaceColourEditor.EditorAlias
            : Constants.PropertyEditors.Aliases.DropDownListFlexible;
        IDataType dataType = await EnsureDropdownCoreAsync(key, name, folderKey, items, editorUiAlias, reconcile, created, skipped, cancellationToken, schemaAlias)
            .ConfigureAwait(false);

        // 0.76: which pictures the Visual Choice editor draws. Not part of the typed drop-down configuration, so it is
        // kept in the stored configuration (and put back when a reconcile rebuilt it from the item list).
        if (visual is null || (dataType.ConfigurationData.TryGetValue("visual", out object? current) && Equals(current?.ToString(), visual)))
        {
            return dataType;
        }

        Dictionary<string, object> configuration = new(dataType.ConfigurationData, StringComparer.Ordinal) { ["visual"] = visual };
        return await ReplaceConfigurationAsync(dataType, configuration, created, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IDataType> EnsureDropdownCoreAsync(
        Guid key,
        string name,
        Guid folderKey,
        IReadOnlyList<string> items,
        string? editorUiAlias,
        bool reconcile,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken,
        string schemaAlias)
    {
        var configuration = new DropDownFlexibleConfiguration { Multiple = false, Items = items.ToList() };
        string uiAlias = editorUiAlias ?? StarterKitDataTypeCatalog.DropdownUiAlias;

        IDataType? existing = await _dataTypes.GetAsync(key).ConfigureAwait(false);
        if (existing is null)
        {
            return await CreateDataTypeAsync(
                    key,
                    name,
                    schemaAlias,
                    uiAlias,
                    folderKey,
                    configuration,
                    ValueStorageType.Nvarchar,
                    created,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (!reconcile)
        {
            skipped.Add("datatype:" + name);
            return existing;
        }

        bool changed = false;
        if (schemaAlias == PropertyEditors.SectionSurfaceColourEditor.EditorAlias &&
            !string.Equals(existing.EditorAlias, schemaAlias, StringComparison.Ordinal))
        {
            if (!_propertyEditors.TryGet(schemaAlias, out IDataEditor? editor) || editor is null)
            {
                throw new InvalidOperationException($"Property editor '{schemaAlias}' is unavailable.");
            }

            existing.Editor = editor;
            existing.ConfigurationData = editor.GetConfigurationEditor().FromConfigurationObject(configuration, _serializer);
            changed = true;
        }

        DropDownFlexibleConfiguration? current = existing.ConfigurationObject as DropDownFlexibleConfiguration;
        if (current is null || !current.Items.SequenceEqual(items, StringComparer.Ordinal))
        {
            existing.ConfigurationData = existing.Editor!.GetConfigurationEditor().FromConfigurationObject(configuration, _serializer);
            changed = true;
        }

        if (!string.Equals(existing.EditorUiAlias, uiAlias, StringComparison.Ordinal))
        {
            existing.EditorUiAlias = uiAlias;
            changed = true;
        }

        if (!changed)
        {
            skipped.Add("datatype:" + name);
            return existing;
        }

        return await UpdateAsync(existing, "datatype-reconciled:" + name, created).ConfigureAwait(false);
    }

    public async Task<IDataType?> EnsureBlockSettingsAsync(
        Guid dataTypeKey,
        Guid contentElementTypeKey,
        Guid settingsElementTypeKey,
        List<string> created,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IDataType? dataType = await _dataTypes.GetAsync(dataTypeKey).ConfigureAwait(false);
        if (dataType is null ||
            !dataType.ConfigurationData.TryGetValue("blocks", out object? raw) || raw is null ||
            System.Text.Json.JsonSerializer.SerializeToNode(raw) is not System.Text.Json.Nodes.JsonArray blocks)
        {
            return dataType;
        }

        bool changed = false;
        foreach (System.Text.Json.Nodes.JsonObject block in blocks.OfType<System.Text.Json.Nodes.JsonObject>())
        {
            if (Guid.TryParse((string?)block["contentElementTypeKey"], out Guid content) && content == contentElementTypeKey &&
                !Guid.TryParse((string?)block["settingsElementTypeKey"], out _))
            {
                block["settingsElementTypeKey"] = settingsElementTypeKey.ToString();
                changed = true;
            }
        }

        if (!changed)
        {
            return dataType;
        }

        Dictionary<string, object> configuration = new(dataType.ConfigurationData) { ["blocks"] = blocks };
        return await ReplaceConfigurationAsync(dataType, configuration, created, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IDataType> EnsureStringEditorAsync(
        Guid key,
        string name,
        Guid folderKey,
        string editorUiAlias,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default) =>
        // Nvarchar storage matches Textstring, so existing text values survive a data type swap.
        await EnsureConfiguredAsync(
                key,
                name,
                Constants.PropertyEditors.Aliases.PlainString,
                editorUiAlias,
                folderKey,
                configuration: null,
                ValueStorageType.Nvarchar,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

    public async Task<IDataType> EnsureDateAsync(
        Guid key,
        string name,
        Guid folderKey,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default)
    {
        // Classic Umbraco.DateTime (available on 17 and 18) configured as a date-only picker.
        IDataType dataType = await EnsureConfiguredAsync(
                key,
                name,
                Constants.PropertyEditors.Aliases.DateTime,
                "Umb.PropertyEditorUi.DatePicker",
                folderKey,
                configuration: null,
                ValueStorageType.Date,
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        if (dataType.ConfigurationData.ContainsKey("format"))
        {
            return dataType;
        }

        Dictionary<string, object> configuration = new(dataType.ConfigurationData, StringComparer.Ordinal)
        {
            ["format"] = "YYYY-MM-DD",
        };
        return await ReplaceConfigurationAsync(dataType, configuration, created, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IDataType> EnsureConfiguredEditorAsync(
        Guid key,
        string name,
        string editorAlias,
        string editorUiAlias,
        Guid folderKey,
        ValueStorageType storageType,
        IReadOnlyDictionary<string, object> configuration,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken = default)
    {
        IDataType dataType = await EnsureConfiguredAsync(
                key, name, editorAlias, editorUiAlias, folderKey, configuration: null, storageType, created, skipped, cancellationToken)
            .ConfigureAwait(false);

        Dictionary<string, object> merged = new(dataType.ConfigurationData, StringComparer.Ordinal);
        bool changed = false;
        foreach ((string configKey, object value) in configuration)
        {
            string wanted = System.Text.Json.JsonSerializer.Serialize(value);
            string? current = merged.TryGetValue(configKey, out object? existing) && existing is not null
                ? System.Text.Json.JsonSerializer.Serialize(existing)
                : null;
            if (!string.Equals(current, wanted, StringComparison.Ordinal))
            {
                merged[configKey] = value;
                changed = true;
            }
        }

        return changed
            ? await ReplaceConfigurationAsync(dataType, merged, created, cancellationToken).ConfigureAwait(false)
            : dataType;
    }

    public async Task<IDataType> ReplaceConfigurationAsync(
        IDataType dataType,
        IDictionary<string, object> configuration,
        List<string> created,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        dataType.ConfigurationData = configuration;
        return await UpdateAsync(dataType, "datatype-reconciled:" + dataType.Name, created).ConfigureAwait(false);
    }

    private async Task<IDataType> UpdateAsync(IDataType dataType, string marker, List<string> created)
    {
        Attempt<IDataType, DataTypeOperationStatus> update =
            await UpdateLockedAsync(dataType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!update.Success || update.Result is null)
        {
            _logger.LogWarning("Could not reconcile data type {DataType}: {Status}", dataType.Name, update.Status);
            return dataType;
        }

        created.Add(marker);
        return update.Result;
    }
}
