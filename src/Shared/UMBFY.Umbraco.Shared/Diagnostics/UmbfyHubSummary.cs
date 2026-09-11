using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Shared.Diagnostics;

/// <summary>Aggregate Hub summary derived from the package registry (no outbound network).</summary>
public sealed class UmbfyHubSummary
{
    public UmbfyHubSummary(
        string hubVersion,
        int installedPackageCount,
        int activePackageCount,
        int warningPackageCount,
        int errorPackageCount,
        int disabledPackageCount)
    {
        HubVersion = Ensure.NotEmpty(hubVersion, nameof(hubVersion));
        InstalledPackageCount = installedPackageCount;
        ActivePackageCount = activePackageCount;
        WarningPackageCount = warningPackageCount;
        ErrorPackageCount = errorPackageCount;
        DisabledPackageCount = disabledPackageCount;
    }

    public string HubVersion { get; }

    public int InstalledPackageCount { get; }

    public int ActivePackageCount { get; }

    public int WarningPackageCount { get; }

    public int ErrorPackageCount { get; }

    public int DisabledPackageCount { get; }

    public static UmbfyHubSummary From(IUmbfyPackageRegistry registry, string hubVersion)
    {
        ArgumentNullException.ThrowIfNull(registry);
        IReadOnlyList<UmbfyPackageInfo> packages = registry.GetAll();

        return new UmbfyHubSummary(
            hubVersion,
            packages.Count,
            packages.Count(package => package.Status == UmbfyPackageStatus.Active),
            packages.Count(package => package.Status == UmbfyPackageStatus.Warning),
            packages.Count(package => package.Status == UmbfyPackageStatus.Error),
            packages.Count(package => package.Status == UmbfyPackageStatus.Disabled));
    }
}
