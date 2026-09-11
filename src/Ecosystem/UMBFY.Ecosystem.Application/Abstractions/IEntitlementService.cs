using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IEntitlementService
{
    Task<IReadOnlyList<PortalEntitlementDto>> ListByOrgAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default);

    Task<PortalEntitlementDto?> GetAsync(
        Guid userId,
        Guid organizationId,
        Guid entitlementId,
        CancellationToken cancellationToken = default);

    Task<PortalEntitlementAssignmentDto> AssignInstallationAsync(
        Guid userId,
        Guid organizationId,
        Guid entitlementId,
        Guid installationId,
        CancellationToken cancellationToken = default);

    Task UnassignInstallationAsync(
        Guid userId,
        Guid organizationId,
        Guid entitlementId,
        Guid installationId,
        CancellationToken cancellationToken = default);

    Task UnassignAsync(
        Guid userId,
        Guid organizationId,
        Guid entitlementId,
        Guid assignmentId,
        CancellationToken cancellationToken = default);
}
