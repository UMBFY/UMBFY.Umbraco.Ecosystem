namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubSummaryResponseModel
{
    public required string HubVersion { get; init; }

    public required int InstalledPackageCount { get; init; }

    public required int ActivePackageCount { get; init; }

    public required int WarningPackageCount { get; init; }

    public required int ErrorPackageCount { get; init; }

    public required int DisabledPackageCount { get; init; }

    /// <summary>Configured Customer Portal origin for deep links. Null when not configured.</summary>
    public string? PortalBaseUrl { get; init; }

    /// <summary>True when this installation is registered with Ecosystem credentials.</summary>
    public bool IsConnected { get; init; }

    /// <summary>Remote organization id after connection. Never includes secrets.</summary>
    public Guid? OrganizationId { get; init; }

    /// <summary>Remote installation id after connection. Never includes secrets.</summary>
    public Guid? InstallationId { get; init; }

    public string? PortalLicensesUrl { get; init; }

    public string? PortalUpdatesUrl { get; init; }

    public string? PortalSupportUrl { get; init; }

    public string? PortalInstallationsUrl { get; init; }
}
