using UMBFY.Umbraco.Shared.Ecosystem;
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
