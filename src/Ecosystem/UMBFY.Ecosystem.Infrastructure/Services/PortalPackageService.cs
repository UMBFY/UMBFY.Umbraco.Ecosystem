using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PortalPackageService : IPortalPackageService
{
    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;

    public PortalPackageService(EcosystemDbContext db, IPortalAuthorizationService authz)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
    }

    public async Task<IReadOnlyList<PortalPackageDto>> ListOrgPackagesAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return Array.Empty<PortalPackageDto>();
        }

        return await BuildAsync(organizationId, packageId: null, cancellationToken).ConfigureAwait(false);
    }

    public async Task<PortalPackageDto?> GetOrgPackageAsync(
        Guid userId,
        Guid organizationId,
        string packageId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(packageId))
        {
            return null;
        }

        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return null;
        }

        IReadOnlyList<PortalPackageDto> packages = await BuildAsync(organizationId, packageId.Trim(), cancellationToken)
            .ConfigureAwait(false);
        return packages.FirstOrDefault();
    }

    private async Task<IReadOnlyList<PortalPackageDto>> BuildAsync(
        Guid organizationId,
        string? packageId,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        IQueryable<CatalogPackage> catalogQuery = _db.CatalogPackages.AsNoTracking();
        if (packageId is not null)
        {
            catalogQuery = catalogQuery.Where(x => x.PackageId == packageId);
        }

        List<CatalogPackage> catalog = await catalogQuery
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<Guid> installationIds = await _db.Installations
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<InstallationPackage> installedRows = await _db.InstallationPackages
            .AsNoTracking()
            .Where(x => installationIds.Contains(x.InstallationId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<string, List<string>> installedById = installedRows
            .GroupBy(x => x.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.Select(x => x.Version).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                StringComparer.OrdinalIgnoreCase);

        var licenses = await (
            from license in _db.Licenses.AsNoTracking()
            join product in _db.Products.AsNoTracking() on license.ProductId equals product.Id
            where license.OrganizationId == organizationId
            select new
            {
                license,
                LookupKey = license.PackageId ?? product.PackageId ?? product.Sku,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<string, string> licenseStatusByPackage = licenses
            .Where(x => !string.IsNullOrWhiteSpace(x.LookupKey))
            .GroupBy(x => x.LookupKey!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => PortalLicenseHumanStatus.FromLicense(
                    g.OrderByDescending(x => x.license.ValidToUtc).First().license.Status,
                    g.OrderByDescending(x => x.license.ValidToUtc).First().license.ValidToUtc,
                    now),
                StringComparer.OrdinalIgnoreCase);

        // Also surface installation-only packages not in catalog.
        HashSet<string> catalogIds = catalog.Select(x => x.PackageId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        IEnumerable<PortalPackageDto> fromCatalog = catalog.Select(pkg =>
        {
            installedById.TryGetValue(pkg.PackageId, out List<string>? versions);
            licenseStatusByPackage.TryGetValue(pkg.PackageId, out string? humanStatus);
            return new PortalPackageDto
            {
                PackageId = pkg.PackageId,
                Name = pkg.Name,
                Description = pkg.Description,
                LatestStableVersion = pkg.LatestStableVersion,
                DocumentationUrl = pkg.DocumentationUrl,
                CatalogStatus = pkg.Status.ToString(),
                Installed = versions is { Count: > 0 },
                InstalledVersions = versions ?? [],
                HasLicense = humanStatus is not null,
                LicenseHumanStatus = humanStatus,
            };
        });

        IEnumerable<PortalPackageDto> fromInstallOnly = installedById
            .Where(kv => !catalogIds.Contains(kv.Key))
            .Where(kv => packageId is null || string.Equals(kv.Key, packageId, StringComparison.OrdinalIgnoreCase))
            .Select(kv =>
            {
                licenseStatusByPackage.TryGetValue(kv.Key, out string? humanStatus);
                return new PortalPackageDto
                {
                    PackageId = kv.Key,
                    Name = kv.Key,
                    Description = null,
                    LatestStableVersion = null,
                    DocumentationUrl = null,
                    CatalogStatus = "Unknown",
                    Installed = true,
                    InstalledVersions = kv.Value,
                    HasLicense = humanStatus is not null,
                    LicenseHumanStatus = humanStatus,
                };
            });

        IEnumerable<PortalPackageDto> combined = fromCatalog.Concat(fromInstallOnly);

        // List view: only packages the org has installed or licensed.
        // Detail lookup by packageId: also return catalog entries so purchase/install CTAs can render.
        if (packageId is null)
        {
            combined = combined.Where(x => x.Installed || x.HasLicense);
        }

        return combined
            .OrderBy(x => x.Name)
            .ToList();
    }
}
