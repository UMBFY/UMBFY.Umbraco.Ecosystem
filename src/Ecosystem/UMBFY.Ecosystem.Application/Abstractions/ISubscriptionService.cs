using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface ISubscriptionService
{
    Task<IReadOnlyList<PortalSubscriptionDto>> ListByOrgAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default);

    Task<PortalSubscriptionDto?> GetAsync(
        Guid userId,
        Guid organizationId,
        Guid subscriptionId,
        CancellationToken cancellationToken = default);

    Task<PortalSubscriptionDto> CancelAsync(
        Guid userId,
        Guid organizationId,
        Guid subscriptionId,
        bool cancelAtPeriodEnd = true,
        CancellationToken cancellationToken = default);
}
