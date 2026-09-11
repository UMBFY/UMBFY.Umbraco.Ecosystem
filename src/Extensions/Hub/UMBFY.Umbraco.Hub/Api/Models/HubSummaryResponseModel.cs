namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubSummaryResponseModel
{
    public required string HubVersion { get; init; }

    public required int InstalledPackageCount { get; init; }

    public required int ActivePackageCount { get; init; }

    public required int WarningPackageCount { get; init; }

    public required int ErrorPackageCount { get; init; }

    public required int DisabledPackageCount { get; init; }
}
