using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Products;

/// <summary>
/// Finds the product that sells a package and sends the customer to it.
/// </summary>
/// <remarks>
/// <para>
/// The product page is addressed by product id, and the Umbraco backoffice knows only a package id —
/// "UMBFY.Umbraco.EnvironmentManager". With nothing to translate between the two, the Hub could only
/// link an unlicensed package to the licences list, which is empty for a customer who has bought
/// nothing: the one place guaranteed to be useless to the person most likely to be shopping.
/// </para>
/// <para>
/// This redirects rather than rendering its own page, so there is one product page to maintain and
/// the customer ends up on the canonical url.
/// </para>
/// </remarks>
public class ByPackageModel : PortalPageModel
{
    private readonly ICatalogClient _catalog;

    public ByPackageModel(
        PortalSession session,
        IOrganizationClient organizations,
        ICatalogClient catalog)
        : base(session, organizations)
    {
        _catalog = catalog;
    }

    public string? PackageId { get; private set; }

    public async Task<IActionResult> OnGetAsync(string packageId, CancellationToken cancellationToken)
    {
        PackageId = packageId;

        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        if (HasError)
        {
            return Page();
        }

        if (string.IsNullOrWhiteSpace(packageId))
        {
            return RedirectToPage("/Products/Index");
        }

        try
        {
            IReadOnlyList<PortalProductDto> products = await _catalog
                .ListProductsAsync(cancellationToken)
                .ConfigureAwait(false);

            PortalProductDto? product = products.FirstOrDefault(p =>
                string.Equals(p.PackageId, packageId, StringComparison.OrdinalIgnoreCase));

            if (product is not null)
            {
                return RedirectToPage("/Products/Details", new { id = product.Id });
            }
        }
        catch (PortalApiException ex)
        {
            return HandleApiException(ex) ?? Page();
        }

        // Nothing sells this package: it may be free, or not on sale yet. The catalogue is more use
        // than an error, so say what happened and show what is available.
        ErrorMessage = $"We could not find a product for \"{packageId}\". It may not be on sale yet.";
        return Page();
    }
}
