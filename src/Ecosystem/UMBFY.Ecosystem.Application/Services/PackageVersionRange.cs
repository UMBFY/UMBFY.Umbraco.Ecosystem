using NuGet.Versioning;

namespace UMBFY.Ecosystem.Application.Services;

/// <summary>Umbraco/Hub version range helpers using NuGet VersionRange semantics.</summary>
public static class PackageVersionRange
{
    public static bool TryParse(string? range, out VersionRange? versionRange)
    {
        versionRange = null;
        if (string.IsNullOrWhiteSpace(range))
        {
            return false;
        }

        return VersionRange.TryParse(range.Trim(), out versionRange);
    }

    public static bool IsSatisfiedBy(string? range, string? version)
    {
        if (string.IsNullOrWhiteSpace(range))
        {
            // Explicit unrestricted.
            return true;
        }

        if (!TryParse(range, out VersionRange? versionRange) || versionRange is null)
        {
            return false;
        }

        if (!NuGetVersion.TryParse(version, out NuGetVersion? nugetVersion))
        {
            return false;
        }

        return versionRange.Satisfies(nugetVersion);
    }

    public static bool MeetsMinimum(string? minimumVersion, string? actualVersion)
    {
        if (string.IsNullOrWhiteSpace(minimumVersion))
        {
            return true;
        }

        if (!NuGetVersion.TryParse(minimumVersion, out NuGetVersion? min)
            || !NuGetVersion.TryParse(actualVersion, out NuGetVersion? actual))
        {
            return false;
        }

        return actual >= min;
    }
}
