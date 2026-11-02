namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubConfigurationListResponseModel
{
    public required IReadOnlyList<HubConfigurationListItemResponseModel> Items { get; init; }
    public required int Total { get; init; }
}
