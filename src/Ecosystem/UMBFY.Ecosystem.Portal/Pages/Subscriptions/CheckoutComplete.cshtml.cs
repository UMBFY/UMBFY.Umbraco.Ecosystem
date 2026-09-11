using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Subscriptions;

public class CheckoutCompleteModel : PortalPageModel
{
    private readonly ICommerceClient _commerce;

    public CheckoutCompleteModel(
        PortalSession session,
        IOrganizationClient organizations,
        ICommerceClient commerce)
        : base(session, organizations)
    {
        _commerce = commerce;
    }

    public string? Message { get; private set; }

    public async Task<IActionResult> OnGetAsync(
        Guid? checkoutSessionId,
        int? testCheckout,
        CancellationToken cancellationToken)
    {
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        if (HasError)
        {
            return Page();
        }

        // Browser redirect alone is not authoritative. For Test provider, the portal
        // asks the API to emit a signed webhook event after verifying session ownership.
        if (checkoutSessionId is Guid sessionId && testCheckout == 1)
        {
            try
            {
                await _commerce.CompleteTestCheckoutAsync(OrganizationId, sessionId, cancellationToken)
                    .ConfigureAwait(false);
                return RedirectToPage("/Subscriptions/Index", new { checkout = "success" });
            }
            catch (PortalApiException ex)
            {
                Message = ex.Message;
                return Page();
            }
        }

        Message = "Checkout return received. Subscription activates after verified payment confirmation.";
        return Page();
    }
}
