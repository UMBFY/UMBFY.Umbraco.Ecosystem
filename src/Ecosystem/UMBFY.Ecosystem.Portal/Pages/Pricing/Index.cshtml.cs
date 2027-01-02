using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;

namespace UMBFY.Ecosystem.Portal.Pages.Pricing;

/// <summary>
/// The public pricing page: every active product and plan, readable without an account. Choosing a plan sends a
/// visitor through sign-up (or sign-in) to that product's page, where the existing checkout takes over.
/// </summary>
[AllowAnonymous]
public class IndexModel : PageModel
{
    private readonly ICatalogClient _catalog;

    public IndexModel(ICatalogClient catalog)
    {
        _catalog = catalog;
    }

    public IReadOnlyList<PublicPricingProductDto> Products { get; private set; } = [];

    public string? ErrorMessage { get; private set; }

    public bool SignedIn => User.Identity?.IsAuthenticated == true;

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            Products = (await _catalog.GetPublicPricingAsync(cancellationToken).ConfigureAwait(false))
                .Select(product => new PublicPricingProductDto
                {
                    Id = product.Id,
                    Name = product.Name,
                    Description = product.Description,
                    PackageId = product.PackageId,
                    DocumentationUrl = product.DocumentationUrl,
                    IconUrl = product.IconUrl,
                    Plans = Order(product.Plans),
                })
                .ToList();
        }
        catch (PortalApiException)
        {
            ErrorMessage = "Plans and prices can't be loaded right now. Please try again in a moment.";
        }

        return Page();
    }

    /// <summary>The product page that takes over once the visitor has an account.</summary>
    public static string ProductPath(Guid productId) => $"/products/{productId:D}";

    /// <summary>Free first, then from cheap to expensive; plans without a price ("Custom") last, as on the product page.</summary>
    public static IReadOnlyList<PortalPlanDto> Order(IEnumerable<PortalPlanDto> plans) =>
        plans
            .OrderByDescending(p => p.IsFree)
            .ThenBy(p => p.CheckoutPrices.Count == 0 ? long.MaxValue : p.CheckoutPrices.Min(x => x.AmountMinorUnits))
            .ToList();
}
