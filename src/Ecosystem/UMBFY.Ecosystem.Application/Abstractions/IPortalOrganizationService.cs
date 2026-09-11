using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPortalOrganizationService
{
    Task<IReadOnlyList<PortalOrganizationDto>> ListForUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<PortalOrganizationDto?> GetAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalMemberDto>> ListMembersAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken = default);
}
