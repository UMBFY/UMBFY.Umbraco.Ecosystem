namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubConfigurationCategoryResponseModel
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required IReadOnlyList<HubConfigurationFieldResponseModel> Fields { get; init; }
}
