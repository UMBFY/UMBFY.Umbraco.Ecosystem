using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

/// <summary>
/// Grants an organization an entitlement without going through a payment provider.
/// </summary>
/// <remarks>
/// Checkout always resolves a payment provider, and the only implemented providers are Stripe and
/// Test — the latter refused in Production. Without an operator grant an organization therefore
/// cannot hold an entitlement at all unless Stripe is live, which blocks invoiced sales, comped
/// partners, hand-extended trials and licensing one's own sites.
/// </remarks>
public interface IAdminEntitlementGrantService
{
    /// <summary>
    /// Creates an active entitlement for the organization on the given plan. The customer assigns it
    /// to an installation from the portal, as they would an entitlement bought through checkout.
    /// </summary>
    Task<AdminGrantedEntitlementDto> GrantAsync(
        Guid operatorId,
        string operatorEmail,
        AdminGrantEntitlementRequest request,
        CancellationToken cancellationToken = default);
}
