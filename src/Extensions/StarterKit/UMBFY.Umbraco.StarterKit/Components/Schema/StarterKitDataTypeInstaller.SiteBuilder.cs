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
        CancellationToken cancellationToken = default);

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
        CancellationToken cancellationToken = default)
    {
        var configuration = new DropDownFlexibleConfiguration { Multiple = false, Items = items.ToList() };
        string uiAlias = editorUiAlias ?? StarterKitDataTypeCatalog.DropdownUiAlias;

        IDataType? existing = await _dataTypes.GetAsync(key).ConfigureAwait(false);
        if (existing is null)
        {
            return await CreateDataTypeAsync(
                    key,
                    name,
                    Constants.PropertyEditors.Aliases.DropDownListFlexible,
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
            await _dataTypes.UpdateAsync(dataType, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!update.Success || update.Result is null)
        {
            _logger.LogWarning("Could not reconcile data type {DataType}: {Status}", dataType.Name, update.Status);
            return dataType;
        }

        created.Add(marker);
        return update.Result;
    }
}
