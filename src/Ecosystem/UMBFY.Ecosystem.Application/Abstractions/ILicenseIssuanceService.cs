using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface ILicenseIssuanceService
{
    Task<PortalCommerceLicenseDto> EnsureLicenseForAssignmentAsync(
        Guid entitlementAssignmentId,
        CancellationToken cancellationToken = default);
}
