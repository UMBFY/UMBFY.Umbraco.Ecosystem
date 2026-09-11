namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubConfigurationListItemResponseModel
{
    public required string PackageId { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public string? Icon { get; init; }
    public required bool CanConfigure { get; init; }
}
