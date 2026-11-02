using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Products;

public class IndexModel : PortalPageModel
{
    private readonly ICatalogClient _catalog;

    public IndexModel(PortalSession session, IOrganizationClient organizations, ICatalogClient catalog)
        : base(session, organizations)
    {
        _catalog = catalog;
    }

    public IReadOnlyList<PortalProductDto> Products { get; private set; } = [];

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
            Products = await _catalog.ListProductsAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (PortalApiException ex)
        {
            IActionResult? handled = HandleApiException(ex);
            if (handled is not null)
            {
                return handled;
            }
        }

        return Page();
    }
}
