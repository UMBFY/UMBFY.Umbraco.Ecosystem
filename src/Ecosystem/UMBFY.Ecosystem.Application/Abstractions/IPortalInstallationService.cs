using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPortalInstallationService
{
    Task<IReadOnlyList<PortalInstallationDto>> ListByOrgAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalInstallationDto?> GetAsync(Guid userId, Guid organizationId, Guid installationId, CancellationToken cancellationToken = default);
}
