using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPortalPackageService
{
    Task<IReadOnlyList<PortalPackageDto>> ListOrgPackagesAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalPackageDto?> GetOrgPackageAsync(Guid userId, Guid organizationId, string packageId, CancellationToken cancellationToken = default);
}
