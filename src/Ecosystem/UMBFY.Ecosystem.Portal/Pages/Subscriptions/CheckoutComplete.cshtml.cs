using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Subscriptions;

public class CheckoutCompleteModel : PortalPageModel
{
    private readonly ICommerceClient _commerce;
    private readonly IInstallationClient _installations;

    public CheckoutCompleteModel(
        PortalSession session,
        IOrganizationClient organizations,
        ICommerceClient commerce,
        IInstallationClient installations)
        : base(session, organizations)
    {
        _commerce = commerce;
        _installations = installations;
    }

    public string? Message { get; private set; }

    public string ContinuationTitle { get; private set; } = "Connect your Umbraco site";

    public string ContinuationDescription { get; private set; } =
        "Install UMBFY Hub on your Umbraco site, then activate your plan capacity.";

    public string ContinuationHref { get; private set; } = "/installations";

    public string ContinuationCta { get; private set; } = "Connect site";

    public async Task<IActionResult> OnGetAsync(
        Guid? checkoutSessionId,
        int? testCheckout,
        Guid? installationId,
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
                Message = "Test checkout submitted. Review your confirmed plans and licences below.";
            }
            catch (PortalApiException ex)
            {
                ErrorMessage = ex.Message;
                return Page();
            }
        }

        Message ??= "Checkout return received. Access becomes available only after verified payment confirmation.";

        try
        {
            IReadOnlyList<PortalInstallationDto> installations = await _installations
                .ListAsync(OrganizationId, cancellationToken)
                .ConfigureAwait(false);
            // The return URL is navigation, not evidence of an entitlement or purchase.
            // If checkout started on a site, only offer that site when it belongs to the active organization.
            PortalInstallationDto? target = installations.FirstOrDefault(i => i.Id == installationId);
            if (target is not null)
            {
                ContinuationTitle = "Return to your connected site";
                ContinuationDescription = "Review its packages and activate any confirmed plan capacity.";
                ContinuationHref = $"/installations/{target.Id:D}?tab=packages";
                ContinuationCta = "View site packages";
            }
            else if (installations.Count > 0)
            {
                ContinuationTitle = "Review licenses";
                ContinuationDescription = "Manage plan capacity and site assignments from Licenses.";
                ContinuationHref = "/licenses";
                ContinuationCta = "View licenses";
            }
            else
            {
                ContinuationTitle = "Connect your Umbraco site";
                ContinuationDescription =
                    "Install UMBFY Hub on your Umbraco site, then return here to activate your plan.";
                ContinuationHref = "/installations";
                ContinuationCta = "Connect site";
            }
        }
        catch (PortalApiException)
        {
            // Keep default connect-site continuation.
        }

        return Page();
    }
}
