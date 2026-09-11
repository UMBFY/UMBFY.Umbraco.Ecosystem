using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Seeding;

public static class PackageReleaseSeeder
{
    private static readonly (string PackageId, string Name, (string Version, bool Breaking, bool Security, string Summary)[] Releases)[] Seeds =
    [
        (
            "UMBFY.Umbraco.ContentGuard",
            "Content Guard",
            [
                ("1.0.0", false, false, "Initial stable Content Guard release."),
                ("1.1.0", false, false, "Improved dependency scanning and portal telemetry."),
                ("2.0.0", true, false, "Major release requiring Umbraco 18."),
            ]),
        (
            "UMBFY.Umbraco.Collaboration",
            "Collaboration",
            [
                ("1.0.0", false, false, "Initial Collaboration release."),
                ("1.0.2", false, true, "Security hardening for shared editing sessions."),
            ]),
        (
            "UMBFY.Umbraco.MediaOrder",
            "Media Order",
            [
                ("0.1.0", false, false, "Initial Media Order preview-stable release."),
            ]),
        (
            "UMBFY.Umbraco.Hub",
            "UMBFY Hub",
            [
                ("0.1.0", false, false, "Initial Hub release."),
            ]),
    ];

    public static async Task SeedAsync(EcosystemDbContext db, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        foreach (var seed in Seeds)
        {
            foreach ((string version, bool breaking, bool security, string summary) in seed.Releases)
            {
                bool exists = await db.PackageReleases
                    .AnyAsync(x => x.PackageId == seed.PackageId && x.Version == version, cancellationToken)
                    .ConfigureAwait(false);
                if (exists)
                {
                    continue;
                }

                string umbracoRange = version.StartsWith("2.", StringComparison.Ordinal)
                    ? "[18.0.0,19.0.0)"
                    : "[17.0.0,19.0.0)";

                db.PackageReleases.Add(new PackageRelease
                {
                    Id = Guid.NewGuid(),
                    PackageId = seed.PackageId,
                    Version = version,
                    Channel = ReleaseChannel.Stable,
                    Status = ReleasePublicationStatus.Published,
                    SupportStatus = version == "1.0.0" && seed.PackageId.Contains("ContentGuard", StringComparison.Ordinal)
                        ? PackageSupportStatus.EndOfSupport
                        : PackageSupportStatus.Supported,
                    ReleasedUtc = now.AddDays(-30),
                    PublishedUtc = now.AddDays(-30),
                    SupportedUmbracoRange = umbracoRange,
                    Summary = summary,
                    ChangesMarkdown = $"- Updates for {seed.Name} {version}",
                    IsBreakingChange = breaking,
                    IsSecurityUpdate = security,
                    IsCritical = security,
                    NugetPackageId = seed.PackageId,
                    CreatedUtc = now,
                    UpdatedUtc = now,
                });
            }

            CatalogPackage? catalog = await db.CatalogPackages
                .FirstOrDefaultAsync(x => x.PackageId == seed.PackageId, cancellationToken)
                .ConfigureAwait(false);
            if (catalog is not null)
            {
                catalog.LatestStableVersion = seed.Releases
                    .Select(r => r.Version)
                    .Where(v => !v.StartsWith("2.", StringComparison.Ordinal))
                    .DefaultIfEmpty(seed.Releases[^1].Version)
                    .OrderByDescending(v => NuGet.Versioning.NuGetVersion.Parse(v))
                    .First();
                catalog.SupportedUmbracoVersions = "[17.0.0,19.0.0)";
                catalog.UpdatedUtc = now;
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
