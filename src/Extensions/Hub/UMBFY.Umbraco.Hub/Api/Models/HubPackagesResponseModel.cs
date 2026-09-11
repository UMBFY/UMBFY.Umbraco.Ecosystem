namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubPackagesResponseModel
{
    public required IReadOnlyList<HubPackageResponseModel> Items { get; init; }

    public required int Total { get; init; }
}
