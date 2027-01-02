using System.Net;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Purchases;

public sealed class DetailsModel(PortalSession session, IOrganizationClient organizations, ICommerceClient commerce)
    : PortalPageModel(session, organizations)
{
    public PortalPurchaseDetailDto? Detail { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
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
            Detail = await commerce.GetPurchaseAsync(OrganizationId, id, cancellationToken).ConfigureAwait(false);
            return Detail is null ? NotFound() : Page();
        }
        catch (PortalApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return NotFound();
        }
        catch (PortalApiException ex)
        {
            return HandleApiException(ex) ?? Page();
        }
    }
}
