using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Seeding;

public static class CatalogPackageSeeder
{
    public static readonly IReadOnlyList<(string Id, string Name, string Description)> SeedPackages =
    [
        ("UMBFY.Umbraco.Hub", "UMBFY Hub for Umbraco", "Shared Hub shell for UMBFY packages."),
        ("UMBFY.Umbraco.MediaOrder", "UMBFY Media Order", "Media ordering for Umbraco."),
        ("UMBFY.Umbraco.ContentGuard", "UMBFY Content Guard", "Content integrity and where-used."),
        ("UMBFY.Umbraco.Collaboration", "UMBFY Collaboration", "Realtime collaboration for Umbraco."),
    ];

    public static async Task SeedAsync(EcosystemDbContext db, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        foreach ((string id, string name, string description) in SeedPackages)
        {
            CatalogPackage? existing = await db.CatalogPackages
                .FirstOrDefaultAsync(x => x.PackageId == id, cancellationToken)
                .ConfigureAwait(false);
            if (existing is not null)
            {
                continue;
            }

            db.CatalogPackages.Add(new CatalogPackage
            {
                PackageId = id,
                Name = name,
                Description = description,
                LatestStableVersion = "0.1.0",
                DocumentationUrl = $"https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/tree/main/src/Extensions",
                Status = CatalogPackageStatus.Active,
                SupportedUmbracoVersions = "[17.0.0,19.0.0)",
                CreatedUtc = now,
                UpdatedUtc = now,
            });
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
