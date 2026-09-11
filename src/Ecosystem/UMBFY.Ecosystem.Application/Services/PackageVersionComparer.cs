using NuGet.Versioning;

namespace UMBFY.Ecosystem.Application.Services;

/// <summary>NuGet-aware version comparison for catalog metadata (no auto-update in HUB-04).</summary>
public static class PackageVersionComparer
{
    public static int Compare(string? left, string? right)
    {
        if (!NuGetVersion.TryParse(left, out NuGetVersion? leftVersion)
            || !NuGetVersion.TryParse(right, out NuGetVersion? rightVersion))
        {
            return string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
        }

        return leftVersion.CompareTo(rightVersion);
    }

    public static bool IsGreaterThan(string? candidate, string? baseline) =>
        Compare(candidate, baseline) > 0;

    public static bool TryParse(string? value, out NuGetVersion? version) =>
        NuGetVersion.TryParse(value, out version);
}
