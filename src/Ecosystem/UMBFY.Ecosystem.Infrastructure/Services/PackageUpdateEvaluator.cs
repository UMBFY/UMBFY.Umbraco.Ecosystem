using Microsoft.EntityFrameworkCore;
using NuGet.Versioning;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PackageUpdateEvaluator : IPackageUpdateEvaluator
{
    private readonly EcosystemDbContext? _db;
    private readonly IPackageReleaseCatalog? _catalog;

    public PackageUpdateEvaluator(EcosystemDbContext db, IPackageReleaseCatalog catalog)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    }

    /// <summary>Pure evaluation helper (no persistence). Prefer DI constructor in production.</summary>
    public PackageUpdateEvaluator()
    {
        _db = null;
        _catalog = null;
    }

    public PackageUpdateEvaluationDto Evaluate(
        string packageId,
        string? packageName,
        string? installedVersion,
        string? umbracoVersion,
        string? hubVersion,
        IReadOnlyList<PackageReleaseDto> publishedReleases,
        ReleaseChannel preferredChannel = ReleaseChannel.Stable)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        publishedReleases ??= [];

        IReadOnlyList<PackageReleaseDto> recommendable = publishedReleases
            .Where(x => x.Status == nameof(ReleasePublicationStatus.Published))
            .Where(x => x.SupportStatus is nameof(PackageSupportStatus.Supported)
                or nameof(PackageSupportStatus.Maintenance))
            .ToList();

        if (recommendable.Count == 0 && publishedReleases.Count == 0)
        {
            return Result(
                packageId,
                packageName,
                PackageUpdateStatus.PackageNotRegistered,
                installedVersion,
                preferredChannel,
                "Package has no registered releases in the Ecosystem catalog.");
        }

        PackageReleaseDto? installedRelease = null;
        if (!string.IsNullOrWhiteSpace(installedVersion))
        {
            installedRelease = publishedReleases.FirstOrDefault(x =>
                string.Equals(x.Version, installedVersion, StringComparison.OrdinalIgnoreCase));
            if (installedRelease is null
                && !PackageVersionComparer.TryParse(installedVersion, out _))
            {
                return Result(
                    packageId,
                    packageName,
                    PackageUpdateStatus.UnknownVersion,
                    installedVersion,
                    preferredChannel,
                    "Installed version is not a valid semantic version and is not registered.");
            }

            if (installedRelease is null)
            {
                return Result(
                    packageId,
                    packageName,
                    PackageUpdateStatus.UnknownVersion,
                    installedVersion,
                    preferredChannel,
                    "Installed version is not registered in the UMBFY release catalog.");
            }
        }

        PackageReleaseDto? latestCompatible = recommendable
            .Where(x => ChannelMatches(x.Channel, preferredChannel))
            .Where(x => PackageVersionRange.IsSatisfiedBy(x.SupportedUmbracoRange, umbracoVersion))
            .Where(x => PackageVersionRange.MeetsMinimum(x.MinimumHubVersion, hubVersion))
            .OrderByDescending(x => NuGetVersion.Parse(x.Version), VersionComparer.VersionRelease)
            .FirstOrDefault();

        PackageReleaseDto? latestStableAny = recommendable
            .Where(x => x.Channel == nameof(ReleaseChannel.Stable))
            .OrderByDescending(x => NuGetVersion.Parse(x.Version), VersionComparer.VersionRelease)
            .FirstOrDefault();

        PackageReleaseDto? latestPreviewAny = recommendable
            .Where(x => x.Channel == nameof(ReleaseChannel.Preview))
            .OrderByDescending(x => NuGetVersion.Parse(x.Version), VersionComparer.VersionRelease)
            .FirstOrDefault();

        bool unsupported = installedRelease is not null
            && installedRelease.SupportStatus is nameof(PackageSupportStatus.EndOfSupport)
                or nameof(PackageSupportStatus.Blocked);

        if (latestCompatible is null)
        {
            PackageReleaseDto? newerIncompatible = recommendable
                .Where(x => ChannelMatches(x.Channel, preferredChannel))
                .Where(x => string.IsNullOrWhiteSpace(installedVersion)
                    || PackageVersionComparer.IsGreaterThan(x.Version, installedVersion))
                .OrderByDescending(x => NuGetVersion.Parse(x.Version), VersionComparer.VersionRelease)
                .FirstOrDefault();

            if (newerIncompatible is not null)
            {
                return new PackageUpdateEvaluationDto
                {
                    PackageId = packageId,
                    PackageName = packageName,
                    Status = PackageUpdateStatus.Incompatible.ToString(),
                    InstalledVersion = installedVersion,
                    LatestCompatibleVersion = null,
                    LatestStableVersion = latestStableAny?.Version,
                    LatestPreviewVersion = latestPreviewAny?.Version,
                    Channel = preferredChannel.ToString(),
                    SecurityUpdateAvailable = false,
                    CriticalUpdateAvailable = false,
                    BreakingChange = newerIncompatible.IsBreakingChange,
                    Reason =
                        $"A newer release ({newerIncompatible.Version}) exists, but it requires Umbraco {newerIncompatible.SupportedUmbracoRange}"
                        + (string.IsNullOrWhiteSpace(newerIncompatible.MinimumHubVersion)
                            ? "."
                            : $" and Hub >= {newerIncompatible.MinimumHubVersion}."),
                    ReleaseNotesSummary = newerIncompatible.Summary,
                    RecommendedReleaseId = null,
                };
            }

            if (unsupported)
            {
                return Result(
                    packageId,
                    packageName,
                    PackageUpdateStatus.Unsupported,
                    installedVersion,
                    preferredChannel,
                    "Installed release is no longer supported and no compatible newer release is available.",
                    latestStableAny?.Version,
                    latestPreviewAny?.Version);
            }

            return Result(
                packageId,
                packageName,
                string.IsNullOrWhiteSpace(installedVersion)
                    ? PackageUpdateStatus.Incompatible
                    : PackageUpdateStatus.Current,
                installedVersion,
                preferredChannel,
                string.IsNullOrWhiteSpace(installedVersion)
                    ? "No compatible published release was found for this installation."
                    : "Installed version is the newest compatible release for this installation.",
                latestStableAny?.Version,
                latestPreviewAny?.Version);
        }

        bool hasNewer = !string.IsNullOrWhiteSpace(installedVersion)
            && PackageVersionComparer.IsGreaterThan(latestCompatible.Version, installedVersion);

        bool security = recommendable.Any(x =>
            ChannelMatches(x.Channel, preferredChannel)
            && x.IsSecurityUpdate
            && PackageVersionRange.IsSatisfiedBy(x.SupportedUmbracoRange, umbracoVersion)
            && PackageVersionRange.MeetsMinimum(x.MinimumHubVersion, hubVersion)
            && (string.IsNullOrWhiteSpace(installedVersion)
                || PackageVersionComparer.IsGreaterThan(x.Version, installedVersion)));

        bool critical = recommendable.Any(x =>
            ChannelMatches(x.Channel, preferredChannel)
            && x.IsCritical
            && PackageVersionRange.IsSatisfiedBy(x.SupportedUmbracoRange, umbracoVersion)
            && PackageVersionRange.MeetsMinimum(x.MinimumHubVersion, hubVersion)
            && (string.IsNullOrWhiteSpace(installedVersion)
                || PackageVersionComparer.IsGreaterThan(x.Version, installedVersion)));

        if (unsupported)
        {
            return new PackageUpdateEvaluationDto
            {
                PackageId = packageId,
                PackageName = packageName,
                Status = PackageUpdateStatus.Unsupported.ToString(),
                InstalledVersion = installedVersion,
                LatestCompatibleVersion = latestCompatible.Version,
                LatestStableVersion = latestStableAny?.Version,
                LatestPreviewVersion = latestPreviewAny?.Version,
                Channel = preferredChannel.ToString(),
                SecurityUpdateAvailable = security,
                CriticalUpdateAvailable = critical,
                BreakingChange = latestCompatible.IsBreakingChange
                    && hasNewer,
                Reason = hasNewer
                    ? $"This version is no longer supported. Upgrade to {latestCompatible.Version}."
                    : "This version is no longer supported.",
                ReleaseNotesSummary = latestCompatible.Summary,
                RecommendedReleaseId = latestCompatible.Id,
            };
        }

        if (preferredChannel == ReleaseChannel.Preview
            && hasNewer
            && latestCompatible.Channel == nameof(ReleaseChannel.Preview))
        {
            return new PackageUpdateEvaluationDto
            {
                PackageId = packageId,
                PackageName = packageName,
                Status = PackageUpdateStatus.PreviewAvailable.ToString(),
                InstalledVersion = installedVersion,
                LatestCompatibleVersion = latestCompatible.Version,
                LatestStableVersion = latestStableAny?.Version,
                LatestPreviewVersion = latestPreviewAny?.Version,
                Channel = preferredChannel.ToString(),
                SecurityUpdateAvailable = security,
                CriticalUpdateAvailable = critical,
                BreakingChange = latestCompatible.IsBreakingChange,
                Reason = $"Preview update {latestCompatible.Version} is available.",
                ReleaseNotesSummary = latestCompatible.Summary,
                RecommendedReleaseId = latestCompatible.Id,
            };
        }

        if (hasNewer || string.IsNullOrWhiteSpace(installedVersion))
        {
            return new PackageUpdateEvaluationDto
            {
                PackageId = packageId,
                PackageName = packageName,
                Status = PackageUpdateStatus.UpdateAvailable.ToString(),
                InstalledVersion = installedVersion,
                LatestCompatibleVersion = latestCompatible.Version,
                LatestStableVersion = latestStableAny?.Version,
                LatestPreviewVersion = latestPreviewAny?.Version,
                Channel = preferredChannel.ToString(),
                SecurityUpdateAvailable = security,
                CriticalUpdateAvailable = critical,
                BreakingChange = latestCompatible.IsBreakingChange,
                Reason = string.IsNullOrWhiteSpace(installedVersion)
                    ? $"Compatible release {latestCompatible.Version} is available."
                    : $"Update available: {installedVersion} → {latestCompatible.Version}.",
                ReleaseNotesSummary = latestCompatible.Summary,
                RecommendedReleaseId = latestCompatible.Id,
            };
        }

        return new PackageUpdateEvaluationDto
        {
            PackageId = packageId,
            PackageName = packageName,
            Status = PackageUpdateStatus.Current.ToString(),
            InstalledVersion = installedVersion,
            LatestCompatibleVersion = latestCompatible.Version,
            LatestStableVersion = latestStableAny?.Version,
            LatestPreviewVersion = latestPreviewAny?.Version,
            Channel = preferredChannel.ToString(),
            SecurityUpdateAvailable = false,
            CriticalUpdateAvailable = false,
            BreakingChange = false,
            Reason = "You're up to date.",
            ReleaseNotesSummary = latestCompatible.Summary,
            RecommendedReleaseId = latestCompatible.Id,
        };
    }

    public async Task<InstallationUpdatesDto> EvaluateInstallationAsync(
        Guid installationId,
        ReleaseChannel preferredChannel = ReleaseChannel.Stable,
        CancellationToken cancellationToken = default)
    {
        if (_db is null || _catalog is null)
        {
            throw new InvalidOperationException("Installation evaluation requires a database-backed evaluator.");
        }

        Installation installation = await _db.Installations.AsNoTracking()
            .Include(x => x.Packages)
            .FirstAsync(x => x.Id == installationId, cancellationToken)
            .ConfigureAwait(false);

        Dictionary<string, string> names = await _db.CatalogPackages.AsNoTracking()
            .ToDictionaryAsync(x => x.PackageId, x => x.Name, StringComparer.OrdinalIgnoreCase, cancellationToken)
            .ConfigureAwait(false);

        List<PackageUpdateEvaluationDto> evaluations = [];
        foreach (InstallationPackage package in installation.Packages
                     .Where(x => x.ReportingStatus == InstallationPackageReportingStatus.Reported)
                     .OrderBy(x => x.PackageId))
        {
            IReadOnlyList<PackageReleaseDto> releases = await _catalog
                .ListPublishedAsync(package.PackageId, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            names.TryGetValue(package.PackageId, out string? name);
            evaluations.Add(Evaluate(
                package.PackageId,
                name,
                package.Version,
                installation.UmbracoVersion,
                installation.HubVersion,
                releases,
                preferredChannel));
        }

        return new InstallationUpdatesDto
        {
            InstallationId = installationId,
            UmbracoVersion = installation.UmbracoVersion,
            HubVersion = installation.HubVersion,
            PreferredChannel = preferredChannel.ToString(),
            Packages = evaluations,
            EvaluatedUtc = DateTimeOffset.UtcNow,
            UpdateStatusAvailable = true,
        };
    }

    private static bool ChannelMatches(string channel, ReleaseChannel preferred) =>
        preferred == ReleaseChannel.Preview
            || string.Equals(channel, nameof(ReleaseChannel.Stable), StringComparison.OrdinalIgnoreCase);

    private static PackageUpdateEvaluationDto Result(
        string packageId,
        string? packageName,
        PackageUpdateStatus status,
        string? installedVersion,
        ReleaseChannel channel,
        string reason,
        string? latestStable = null,
        string? latestPreview = null) =>
        new()
        {
            PackageId = packageId,
            PackageName = packageName,
            Status = status.ToString(),
            InstalledVersion = installedVersion,
            LatestCompatibleVersion = null,
            LatestStableVersion = latestStable,
            LatestPreviewVersion = latestPreview,
            Channel = channel.ToString(),
            SecurityUpdateAvailable = false,
            CriticalUpdateAvailable = false,
            BreakingChange = false,
            Reason = reason,
        };
}
