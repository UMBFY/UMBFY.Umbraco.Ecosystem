using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPortalAuthorizationService
{
    /// <summary>
    /// Ensures the user is a member of the organization (optionally meeting a minimum role).
    /// Returns false when membership is missing or insufficient (caller should return 403).
    /// </summary>
    Task<bool> EnsureMembershipAsync(
        Guid userId,
        Guid organizationId,
        OrganizationMembershipRole? minRole = null,
        CancellationToken cancellationToken = default);
}
