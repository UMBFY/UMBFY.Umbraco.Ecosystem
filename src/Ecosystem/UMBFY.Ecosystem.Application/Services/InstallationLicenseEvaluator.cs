using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Services;

/// <summary>The licence situation of one installation, as operators read it in Admin.</summary>
public enum InstallationLicenseState
{
    /// <summary>No licence covers the installation (free use, or not bought yet).</summary>
    None = 0,

    /// <summary>Every licence that covers it has ended (expired, revoked or suspended).</summary>
    Expired = 1,

    /// <summary>Only grace-period licences: it still works, but payment or renewal is overdue.</summary>
    Grace = 2,

    /// <summary>Only trial licences.</summary>
    Trial = 3,

    /// <summary>At least one paid licence is active.</summary>
    Licensed = 4,
}

/// <summary>The licence state of an installation and the packages its usable licences cover.</summary>
public sealed record InstallationLicenseSummary(InstallationLicenseState State, IReadOnlyList<string> LicensedPackageIds);

/// <summary>
/// Which licences cover an installation and what that means. A licence covers an installation when it is assigned
/// to it, or when it belongs to the installation's organisation without an installation (organisation-wide).
/// Pure, so Admin's list, filters and export share one rule.
/// </summary>
public static class InstallationLicenseEvaluator
{
    public static bool Covers(License license, Installation installation)
    {
        ArgumentNullException.ThrowIfNull(license);
        ArgumentNullException.ThrowIfNull(installation);
        return license.InstallationId is { } assigned
            ? assigned == installation.Id
            : license.OrganizationId == installation.OrganizationId;
    }

    /// <summary>The state of one licence at <paramref name="now"/>, taking its dates into account.</summary>
    public static InstallationLicenseState StateOf(License license, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(license);
        if (license.ValidFromUtc is { } from && from > now)
        {
            return InstallationLicenseState.None;
        }

        bool ended = license.ValidToUtc is { } to && to < now;
        bool inGrace = license.GraceUntilUtc is { } grace && grace >= now;
        return license.Status switch
        {
            LicenseStatus.Active when !ended => InstallationLicenseState.Licensed,
            LicenseStatus.Trial when !ended => InstallationLicenseState.Trial,
            LicenseStatus.Grace when !ended || inGrace => InstallationLicenseState.Grace,
            LicenseStatus.Active or LicenseStatus.Trial when ended && inGrace => InstallationLicenseState.Grace,
            _ => InstallationLicenseState.Expired,
        };
    }

    /// <summary>The best state among the licences that cover the installation, and the packages they unlock.</summary>
    public static InstallationLicenseSummary Evaluate(Installation installation, IEnumerable<License> licenses, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(licenses);
        InstallationLicenseState best = InstallationLicenseState.None;
        SortedSet<string> packages = new(StringComparer.OrdinalIgnoreCase);
        foreach (License license in licenses.Where(l => Covers(l, installation)))
        {
            InstallationLicenseState state = StateOf(license, now);
            if (state > best)
            {
                best = state;
            }

            if (state >= InstallationLicenseState.Grace && !string.IsNullOrWhiteSpace(license.PackageId))
            {
                packages.Add(license.PackageId.Trim());
            }
        }

        return new InstallationLicenseSummary(best, packages.ToArray());
    }
}
