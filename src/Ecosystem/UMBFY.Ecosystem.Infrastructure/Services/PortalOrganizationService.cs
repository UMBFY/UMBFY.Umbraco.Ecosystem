using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PortalOrganizationService : IPortalOrganizationService
{
    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;

    public PortalOrganizationService(EcosystemDbContext db, IPortalAuthorizationService authz)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
    }

    public async Task<IReadOnlyList<PortalOrganizationDto>> ListForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _db.OrganizationMemberships
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .Include(x => x.Organization)
            .OrderBy(x => x.Organization!.Name)
            .Select(x => new PortalOrganizationDto
            {
                Id = x.OrganizationId,
                Name = x.Organization!.Name,
                Status = x.Organization.Status.ToString(),
                Role = x.Role.ToString(),
                CreatedUtc = x.Organization.CreatedUtc,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<PortalOrganizationDto?> GetAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return null;
        }

        return await _db.OrganizationMemberships
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.OrganizationId == organizationId)
            .Include(x => x.Organization)
            .Select(x => new PortalOrganizationDto
            {
                Id = x.OrganizationId,
                Name = x.Organization!.Name,
                Status = x.Organization.Status.ToString(),
                Role = x.Role.ToString(),
                CreatedUtc = x.Organization.CreatedUtc,
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PortalMemberDto>> ListMembersAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return Array.Empty<PortalMemberDto>();
        }

        return await _db.OrganizationMemberships
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .Include(x => x.User)
            .OrderByDescending(x => x.Role)
            .ThenBy(x => x.User!.Email)
            .Select(x => new PortalMemberDto
            {
                UserId = x.UserId,
                Email = x.User!.Email,
                DisplayName = x.User.DisplayName,
                Role = x.Role.ToString(),
                JoinedUtc = x.CreatedUtc,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
