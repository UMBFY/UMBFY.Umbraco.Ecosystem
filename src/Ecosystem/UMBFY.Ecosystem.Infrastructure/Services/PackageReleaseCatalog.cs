using Microsoft.EntityFrameworkCore;
using NuGet.Versioning;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PackageReleaseCatalog : IPackageReleaseCatalog
{
    private readonly EcosystemDbContext _db;

    public PackageReleaseCatalog(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<PackageReleaseDto>> ListPublishedAsync(
        string packageId,
        ReleaseChannel? channel = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        List<PackageRelease> rows = await _db.PackageReleases.AsNoTracking()
            .Where(x => x.PackageId == packageId
                && (x.Status == ReleasePublicationStatus.Published
                    || x.Status == ReleasePublicationStatus.Deprecated))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IEnumerable<PackageRelease> filtered = rows;
        if (channel is { } preferred)
        {
            filtered = filtered.Where(x => x.Channel == preferred);
        }

        return filtered
            .OrderByDescending(x => NuGetVersion.Parse(x.Version), VersionComparer.VersionRelease)
            .Select(Map)
            .ToList();
    }

    public async Task<PackageReleaseDto?> GetAsync(
        string packageId,
        string version,
        CancellationToken cancellationToken = default)
    {
        PackageRelease? row = await _db.PackageReleases.AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.PackageId == packageId && x.Version == version,
                cancellationToken)
            .ConfigureAwait(false);
        return row is null ? null : Map(row);
    }

    public Task<PackageReleaseDto?> GetLatestStableAsync(
        string packageId,
        CancellationToken cancellationToken = default) =>
        GetLatestCompatibleAsync(packageId, umbracoVersion: null, hubVersion: null, ReleaseChannel.Stable, cancellationToken);

    public Task<PackageReleaseDto?> GetLatestPreviewAsync(
        string packageId,
        CancellationToken cancellationToken = default) =>
        GetLatestCompatibleAsync(packageId, umbracoVersion: null, hubVersion: null, ReleaseChannel.Preview, cancellationToken);

    public async Task<PackageReleaseDto?> GetLatestCompatibleAsync(
        string packageId,
        string? umbracoVersion,
        string? hubVersion,
        ReleaseChannel channel = ReleaseChannel.Stable,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<PackageReleaseDto> published = await ListPublishedAsync(packageId, channel, cancellationToken)
            .ConfigureAwait(false);

        return published
            .Where(x => x.Status == nameof(ReleasePublicationStatus.Published)
                && x.SupportStatus is nameof(PackageSupportStatus.Supported)
                    or nameof(PackageSupportStatus.Maintenance))
            .Where(x => umbracoVersion is null
                || PackageVersionRange.IsSatisfiedBy(x.SupportedUmbracoRange, umbracoVersion))
            .Where(x => hubVersion is null
                || PackageVersionRange.MeetsMinimum(x.MinimumHubVersion, hubVersion))
            .OrderByDescending(x => NuGetVersion.Parse(x.Version), VersionComparer.VersionRelease)
            .FirstOrDefault();
    }

    internal static PackageReleaseDto Map(PackageRelease release) => new()
    {
        Id = release.Id,
        PackageId = release.PackageId,
        Version = release.Version,
        Channel = release.Channel.ToString(),
        Status = release.Status.ToString(),
        SupportStatus = release.SupportStatus.ToString(),
        ReleasedUtc = release.ReleasedUtc,
        SupportedUmbracoRange = release.SupportedUmbracoRange,
        MinimumHubVersion = release.MinimumHubVersion,
        Summary = ReleaseNotesSanitizer.StripHtml(release.Summary),
        ChangesMarkdown = ReleaseNotesSanitizer.StripHtml(release.ChangesMarkdown),
        FixesMarkdown = ReleaseNotesSanitizer.StripHtml(release.FixesMarkdown),
        BreakingChangesMarkdown = ReleaseNotesSanitizer.StripHtml(release.BreakingChangesMarkdown),
        UpgradeNotesMarkdown = ReleaseNotesSanitizer.StripHtml(release.UpgradeNotesMarkdown),
        ChangelogUrl = release.ChangelogUrl,
        PackageDownloadUrl = release.PackageDownloadUrl,
        NugetPackageId = release.NugetPackageId,
        IsSecurityUpdate = release.IsSecurityUpdate,
        IsCritical = release.IsCritical,
        IsBreakingChange = release.IsBreakingChange,
    };
}
