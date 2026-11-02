using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Billing;

public class InvoiceModel : PortalPageModel
{
    private readonly IBillingClient _billing;

    public InvoiceModel(PortalSession session, IOrganizationClient organizations, IBillingClient billing)
        : base(session, organizations)
    {
        _billing = billing;
    }

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public PortalInvoiceDetailDto? Invoice { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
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

        try
        {
            Invoice = await _billing.GetInvoiceAsync(OrganizationId, Id, cancellationToken).ConfigureAwait(false);
            if (Invoice is null)
            {
                return NotFound();
            }
        }
        catch (PortalApiException ex)
        {
            return HandleApiException(ex) ?? Page();
        }

        return Page();
    }
}
