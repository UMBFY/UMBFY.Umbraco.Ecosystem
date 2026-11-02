using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPortalSupportService
{
    Task<IReadOnlyList<PortalSupportDto>> ListByOrgAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalSupportDto?> GetAsync(Guid userId, Guid organizationId, Guid submissionId, CancellationToken cancellationToken = default);

    Task<PortalSupportDto> CreateAsync(Guid userId, Guid organizationId, PortalSupportCreateRequest request, CancellationToken cancellationToken = default);
}
