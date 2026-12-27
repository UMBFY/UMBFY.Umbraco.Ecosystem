using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubPackageResponseModel
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Description { get; init; }

    public required string Version { get; init; }

    public string? Icon { get; init; }

    public string? DocumentationUrl { get; init; }

    public required string Status { get; init; }

    public required IReadOnlyList<string> Capabilities { get; init; }

    public string? LicenseStatus { get; init; }

    public string? LicensePlan { get; init; }

    /// <summary>How many sites the licence covers; null for any number.</summary>
    public int? LicenseSites { get; init; }

    public string? ManageSubscriptionUrl { get; init; }

    public string? UpdateStatus { get; init; }

    public string? LatestCompatibleVersion { get; init; }

    public string? UpdateReason { get; init; }

    public string? ReleaseNotesSummary { get; init; }

    public bool SecurityUpdateAvailable { get; init; }

    public bool CriticalUpdateAvailable { get; init; }

    public bool BreakingChange { get; init; }

    public bool UpdateStatusAvailable { get; init; } = true;

    public DateTimeOffset? UpdateLastCheckedUtc { get; init; }

    public static HubPackageResponseModel From(
        UmbfyPackageInfo package,
        UmbfyInstallationLicenseDto? license = null,
        UmbfyPackageUpdateEvaluationDto? update = null,
        bool updateStatusAvailable = true,
        DateTimeOffset? updateLastCheckedUtc = null) =>
        new()
        {
            Id = package.Id,
            Name = package.Name,
            Description = package.Description,
            Version = package.Version,
            Icon = package.Icon,
            DocumentationUrl = package.DocumentationUrl,
            Status = package.Status.ToString(),
            Capabilities = ExpandCapabilities(package.Capabilities),
            LicenseStatus = license?.HumanStatus,
            LicensePlan = license?.PlanName,
            LicenseSites = license?.SiteAllowance,
            ManageSubscriptionUrl = license?.ManageSubscriptionUrl,
            UpdateStatus = updateStatusAvailable
                ? (update?.Status ?? "UnknownVersion")
                : "Unavailable",
            LatestCompatibleVersion = update?.LatestCompatibleVersion,
            UpdateReason = updateStatusAvailable
                ? update?.Reason
                : "Update status unavailable.",
            ReleaseNotesSummary = update?.ReleaseNotesSummary,
            SecurityUpdateAvailable = updateStatusAvailable && (update?.SecurityUpdateAvailable ?? false),
            CriticalUpdateAvailable = updateStatusAvailable && (update?.CriticalUpdateAvailable ?? false),
            BreakingChange = updateStatusAvailable && (update?.BreakingChange ?? false),
            UpdateStatusAvailable = updateStatusAvailable,
            UpdateLastCheckedUtc = updateLastCheckedUtc,
        };

    /// <summary>
    /// The same package, with the licence taken from the Hub's cached licence context instead of the portal. Used by
    /// the header app, which loads with every backoffice session and so must never wait on the portal.
    /// </summary>
    public static HubPackageResponseModel FromCached(
        UmbfyPackageInfo package,
        UmbfyLicenseInfo? license,
        UmbfyPackageUpdateEvaluationDto? update,
        bool updateStatusAvailable,
        DateTimeOffset? updateLastCheckedUtc)
    {
        HubPackageResponseModel model = From(package, null, update, updateStatusAvailable, updateLastCheckedUtc);
        string? status = DescribeLicence(license?.State);
        if (status is null || license is null)
        {
            return model;
        }

        return new HubPackageResponseModel
        {
            Id = model.Id,
            Name = model.Name,
            Description = model.Description,
            Version = model.Version,
            Icon = model.Icon,
            DocumentationUrl = model.DocumentationUrl,
            Status = model.Status,
            Capabilities = model.Capabilities,
            LicenseStatus = status,
            LicensePlan = license.PlanName,
            LicenseSites = license.SiteAllowance,
            ManageSubscriptionUrl = license.ManageSubscriptionUrl,
            UpdateStatus = model.UpdateStatus,
            LatestCompatibleVersion = model.LatestCompatibleVersion,
            UpdateReason = model.UpdateReason,
            ReleaseNotesSummary = model.ReleaseNotesSummary,
            SecurityUpdateAvailable = model.SecurityUpdateAvailable,
            CriticalUpdateAvailable = model.CriticalUpdateAvailable,
            BreakingChange = model.BreakingChange,
            UpdateStatusAvailable = model.UpdateStatusAvailable,
            UpdateLastCheckedUtc = model.UpdateLastCheckedUtc,
        };
    }

    /// <summary>
    /// The words the dashboard shows for a licence state. Unknown, Unlicensed and Unavailable give none: a free
    /// package has no licence, and a portal that could not be reached is not the licence's fault.
    /// </summary>
    public static string? DescribeLicence(UmbfyLicenseState? state) => state switch
    {
        UmbfyLicenseState.Active => "Active",
        UmbfyLicenseState.Trial => "Trial",
        UmbfyLicenseState.Grace => "Grace period",
        UmbfyLicenseState.Expired => "Expired",
        UmbfyLicenseState.Suspended => "Suspended",
        UmbfyLicenseState.Revoked => "Revoked",
        _ => null,
    };

    private static IReadOnlyList<string> ExpandCapabilities(UmbfyPackageCapabilities capabilities)
    {
        if (capabilities == UmbfyPackageCapabilities.None)
        {
            return [];
        }

        var names = new List<string>(4);
        if (capabilities.HasFlag(UmbfyPackageCapabilities.Documentation))
        {
            names.Add(nameof(UmbfyPackageCapabilities.Documentation));
        }

        if (capabilities.HasFlag(UmbfyPackageCapabilities.Configuration))
        {
            names.Add(nameof(UmbfyPackageCapabilities.Configuration));
        }

        if (capabilities.HasFlag(UmbfyPackageCapabilities.Health))
        {
            names.Add(nameof(UmbfyPackageCapabilities.Health));
        }

        if (capabilities.HasFlag(UmbfyPackageCapabilities.Support))
        {
            names.Add(nameof(UmbfyPackageCapabilities.Support));
        }

        return names;
    }
}
