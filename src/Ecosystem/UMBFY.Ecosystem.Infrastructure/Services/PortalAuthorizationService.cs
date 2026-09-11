using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PortalAuthorizationService : IPortalAuthorizationService
{
    private readonly EcosystemDbContext _db;

    public PortalAuthorizationService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<bool> EnsureMembershipAsync(
        Guid userId,
        Guid organizationId,
        OrganizationMembershipRole? minRole = null,
        CancellationToken cancellationToken = default)
    {
        OrganizationMembershipRole? role = await _db.OrganizationMemberships
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.OrganizationId == organizationId)
            .Select(x => (OrganizationMembershipRole?)x.Role)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (role is null)
        {
            return false;
        }

        return minRole is null || role.Value >= minRole.Value;
    }
}
