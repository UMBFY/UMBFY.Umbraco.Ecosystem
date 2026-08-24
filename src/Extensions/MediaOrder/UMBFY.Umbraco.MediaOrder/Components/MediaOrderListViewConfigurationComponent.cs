using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.MediaOrder.Components;

/// <summary>
/// Ensures the built-in Media list view includes the properties required for server-side sorting.
/// </summary>
public sealed class MediaOrderListViewConfigurationComponent : IAsyncComponent
{
    private static readonly (string Alias, bool IsSystem)[] RequiredProperties =
    [
        (MediaOrderSortField.CreateDate, true),
        (MediaOrderSortField.FileSize, true),
    ];

    private readonly IDataTypeService _dataTypeService;
    private readonly IRuntimeState _runtimeState;

    public MediaOrderListViewConfigurationComponent(IDataTypeService dataTypeService, IRuntimeState runtimeState)
    {
        _dataTypeService = dataTypeService;
        _runtimeState = runtimeState;
    }

    public async Task InitializeAsync(bool isRuntime, CancellationToken cancellationToken)
    {
        if (!isRuntime || _runtimeState.Level < RuntimeLevel.Run)
        {
            return;
        }

        IDataType? dataType = await _dataTypeService.GetAsync(Constants.DataTypes.Guids.ListViewMediaGuid);
        if (dataType is null)
        {
            return;
        }

        ListViewConfiguration configuration = dataType.ConfigurationObject as ListViewConfiguration ?? new ListViewConfiguration();
        List<ListViewConfiguration.Property> includeProperties = configuration.IncludeProperties?.ToList() ?? [];

        bool changed = false;
        foreach ((string alias, bool isSystem) in RequiredProperties)
        {
            if (includeProperties.Exists(property =>
                    !string.IsNullOrWhiteSpace(property?.Alias) &&
                    property.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            includeProperties.Add(new ListViewConfiguration.Property
            {
                Alias = alias,
                IsSystem = isSystem,
            });
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        configuration.IncludeProperties = includeProperties.ToArray();

        if (dataType is not DataType concreteDataType)
        {
            return;
        }

        Dictionary<string, object> configurationData = concreteDataType.ConfigurationData is { Count: > 0 } existing
            ? new Dictionary<string, object>(existing, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        configurationData["includeProperties"] = configuration.IncludeProperties
            .Select(property => new Dictionary<string, object>
            {
                ["alias"] = property.Alias ?? string.Empty,
                ["isSystem"] = property.IsSystem,
            })
            .ToArray();

        concreteDataType.SetConfigurationData(configurationData);

        await _dataTypeService.UpdateAsync(dataType, Constants.Security.SuperUserKey);
    }

    public Task TerminateAsync(bool isRuntime, CancellationToken cancellationToken) => Task.CompletedTask;
}
