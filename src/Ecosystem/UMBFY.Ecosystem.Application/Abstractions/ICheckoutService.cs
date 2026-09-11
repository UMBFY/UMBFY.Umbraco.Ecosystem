using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface ICheckoutService
{
    Task<PortalCheckoutResultDto> CreateCheckoutAsync(
        Guid userId,
        Guid organizationId,
        Guid planId,
        Guid priceId,
        string successUrl,
        string cancelUrl,
        bool startTrial = false,
        CancellationToken cancellationToken = default);

    Task CompleteTestCheckoutAsync(
        Guid userId,
        Guid organizationId,
        Guid checkoutSessionId,
        CancellationToken cancellationToken = default);
}
