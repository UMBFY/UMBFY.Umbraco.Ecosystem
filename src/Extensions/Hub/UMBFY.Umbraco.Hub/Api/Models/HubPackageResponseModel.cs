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

    public string? ManageSubscriptionUrl { get; init; }

    public static HubPackageResponseModel From(
        UmbfyPackageInfo package,
        UmbfyInstallationLicenseDto? license = null) =>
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
            ManageSubscriptionUrl = license?.ManageSubscriptionUrl,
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
