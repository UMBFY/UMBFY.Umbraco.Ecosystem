using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPortalLicenseService
{
    Task<IReadOnlyList<PortalLicenseDto>> ListByOrgAsync(
        Guid userId,
        Guid organizationId,
        string? statusFilter = null,
        CancellationToken cancellationToken = default);
}
