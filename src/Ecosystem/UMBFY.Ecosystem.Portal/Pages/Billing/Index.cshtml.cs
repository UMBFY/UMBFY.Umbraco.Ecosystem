using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Billing;

public class IndexModel : PortalPageModel
{
    private readonly IBillingClient _billing;

    public IndexModel(PortalSession session, IOrganizationClient organizations, IBillingClient billing)
        : base(session, organizations)
    {
        _billing = billing;
    }

    public PortalBillingOverviewDto? Overview { get; private set; }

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
            Overview = await _billing.GetOverviewAsync(OrganizationId, cancellationToken).ConfigureAwait(false);
        }
        catch (PortalApiException ex)
        {
            return HandleApiException(ex) ?? Page();
        }

        return Page();
    }
}
