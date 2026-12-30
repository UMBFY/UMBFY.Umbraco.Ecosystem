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

    /// <summary>True when this installation is claimed by a customer organization.</summary>
    public bool IsConnected { get; init; }

    /// <summary>Remote organization id after connection. Never includes secrets.</summary>
    public Guid? OrganizationId { get; init; }

    /// <summary>Remote installation id after connection. Never includes secrets.</summary>
    public Guid? InstallationId { get; init; }

    public string? PortalLicensesUrl { get; init; }

    public string? PortalUpdatesUrl { get; init; }

    public string? PortalSupportUrl { get; init; }

    public string? PortalInstallationsUrl { get; init; }

    /// <summary>The site may connect to UMBFY (<c>UMBFY:Ecosystem:Enabled</c> is not false).</summary>
    public bool ConnectionAvailable { get; init; }

    /// <summary>This user may connect it now: the connection is available and they are an administrator.</summary>
    public bool CanConnect { get; init; }

    /// <summary>
    /// Whether the backoffice is being served from a development host.
    /// </summary>
    /// <remarks>
    /// On localhost, a loopback address or a .localhost, .local or .test name, every feature is
    /// already enabled and no licence applies. Asking someone to connect an account there invites
    /// them to spend a site of their allowance on a machine that never needed one, and the site
    /// count is what they are paying for.
    /// </remarks>
    public bool IsDevelopmentHost { get; init; }
}
