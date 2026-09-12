using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Billing;

public class PaymentMethodModel : PortalPageModel
{
    private readonly IBillingClient _billing;

    public PaymentMethodModel(PortalSession session, IOrganizationClient organizations, IBillingClient billing)
        : base(session, organizations)
    {
        _billing = billing;
    }

    public string? Banner { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        return gate ?? Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        try
        {
            string returnUrl = $"{Request.Scheme}://{Request.Host}/billing";
            PortalPaymentMethodSessionDto? sessionDto = await _billing
                .CreatePaymentMethodSessionAsync(OrganizationId, returnUrl, cancellationToken)
                .ConfigureAwait(false);
            if (sessionDto?.Url is string url
                && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
                && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                return Redirect(url);
            }

            Banner = "Payment method session was not available.";
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return Page();
    }
}
