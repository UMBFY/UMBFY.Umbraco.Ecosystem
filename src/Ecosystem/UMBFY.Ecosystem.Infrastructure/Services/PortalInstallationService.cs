using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PortalInstallationService : IPortalInstallationService
{
    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;

    public PortalInstallationService(EcosystemDbContext db, IPortalAuthorizationService authz)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
    }

    public async Task<IReadOnlyList<PortalInstallationDto>> ListByOrgAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return Array.Empty<PortalInstallationDto>();
        }

        List<Installation> installations = await _db.Installations
            .AsNoTracking()
            .Include(x => x.Packages)
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        installations = installations
            .OrderByDescending(x => x.LastSeenUtc)
            .ThenBy(x => x.CreatedUtc)
            .ToList();

        PackageEnrichment enrichment = await LoadEnrichmentAsync(organizationId, cancellationToken)
            .ConfigureAwait(false);
        return installations.Select(x => Map(x, enrichment)).ToList();
    }

    public async Task<PortalInstallationDto?> GetAsync(
        Guid userId,
        Guid organizationId,
        Guid installationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return null;
        }

        Installation? installation = await _db.Installations
            .AsNoTracking()
            .Include(x => x.Packages)
            .FirstOrDefaultAsync(
                x => x.Id == installationId && x.OrganizationId == organizationId,
                cancellationToken)
            .ConfigureAwait(false);

        if (installation is null)
        {
            return null;
        }

        PackageEnrichment enrichment = await LoadEnrichmentAsync(organizationId, cancellationToken)
            .ConfigureAwait(false);
        return Map(installation, enrichment);
    }

    internal static PortalInstallationDto Map(Installation installation) =>
        Map(installation, PackageEnrichment.Empty);

    internal static PortalInstallationDto Map(Installation installation, PackageEnrichment enrichment) => new()
    {
        Id = installation.Id,
        InstallationKey = installation.InstallationKey,
        DisplayName = installation.DisplayName,
        Domain = installation.Domain,
        Environment = installation.Environment.ToString(),
        UmbracoVersion = installation.UmbracoVersion,
        HubVersion = installation.HubVersion,
        Status = installation.Status.ToString(),
        CreatedUtc = installation.CreatedUtc,
        LastSeenUtc = installation.LastSeenUtc,
        Packages = installation.Packages
            .OrderBy(p => p.PackageId)
            .Select(p => new PortalInstallationPackageDto
            {
                PackageId = p.PackageId,
                Version = p.Version,
                Name = enrichment.Names.TryGetValue(p.PackageId, out string? name) ? name : p.PackageId,
                LicenseHumanStatus = enrichment.LicenseStatuses.TryGetValue(p.PackageId, out string? status)
                    ? status
                    : null,
            })
            .ToList(),
    };

    private async Task<PackageEnrichment> LoadEnrichmentAsync(Guid organizationId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Dictionary<string, string> names = await _db.CatalogPackages
            .AsNoTracking()
            .ToDictionaryAsync(x => x.PackageId, x => x.Name, StringComparer.OrdinalIgnoreCase, cancellationToken)
            .ConfigureAwait(false);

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

        Dictionary<string, string> licenseStatuses = licenses
            .Where(x => !string.IsNullOrWhiteSpace(x.LookupKey))
            .GroupBy(x => x.LookupKey!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var latest = g.OrderByDescending(x => x.license.ValidToUtc).First();
                    return PortalLicenseHumanStatus.FromLicense(
                        latest.license.Status,
                        latest.license.ValidToUtc,
                        now);
                },
                StringComparer.OrdinalIgnoreCase);

        return new PackageEnrichment(names, licenseStatuses);
    }

    internal sealed record PackageEnrichment(
        IReadOnlyDictionary<string, string> Names,
        IReadOnlyDictionary<string, string> LicenseStatuses)
    {
        public static PackageEnrichment Empty { get; } = new(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
    }
}
