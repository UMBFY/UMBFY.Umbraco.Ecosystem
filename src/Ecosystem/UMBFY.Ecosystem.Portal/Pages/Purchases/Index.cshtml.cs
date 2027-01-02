using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Purchases;

public sealed class IndexModel(PortalSession session, IOrganizationClient organizations, ICommerceClient commerce)
    : PortalPageModel(session, organizations)
{
    public const int PageSize = 50;
    public int Skip { get; private set; }
    public PortalPurchasePageDto Purchases { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(int? skip, CancellationToken cancellationToken)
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

        Skip = Math.Clamp(skip ?? 0, 0, 10000);
        try
        {
            PortalPurchasePageDto? result = await commerce.ListPurchasesAsync(OrganizationId, Skip, PageSize, cancellationToken)
                .ConfigureAwait(false);
            if (result is null)
            {
                ErrorMessage = "Purchase history is unavailable.";
            }
            else
            {
                Purchases = result;
            }
        }
        catch (PortalApiException ex)
        {
            return HandleApiException(ex) ?? Page();
        }

        return Page();
    }
}
