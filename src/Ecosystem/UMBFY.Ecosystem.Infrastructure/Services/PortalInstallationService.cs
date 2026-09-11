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
            .OrderByDescending(x => x.LastSeenUtc)
            .ThenBy(x => x.CreatedUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return installations.Select(Map).ToList();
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

        return installation is null ? null : Map(installation);
    }

    internal static PortalInstallationDto Map(Installation installation) => new()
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
            })
            .ToList(),
    };
}
