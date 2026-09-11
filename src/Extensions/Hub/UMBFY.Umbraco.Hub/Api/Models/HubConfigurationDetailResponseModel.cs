namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubConfigurationDetailResponseModel
{
    public required string PackageId { get; init; }
    public required string Title { get; init; }
    public string? Description { get; init; }
    public string? CustomElement { get; init; }
    public required bool CanConfigure { get; init; }
    public required IReadOnlyList<HubConfigurationCategoryResponseModel> Categories { get; init; }
    public required IReadOnlyDictionary<string, object?> Values { get; init; }
}
