using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Products;

public class DetailsModel : PortalPageModel
{
    private readonly ICatalogClient _catalog;
    private readonly ICommerceClient _commerce;

    public DetailsModel(
        PortalSession session,
        IOrganizationClient organizations,
        ICatalogClient catalog,
        ICommerceClient commerce)
        : base(session, organizations)
    {
        _catalog = catalog;
        _commerce = commerce;
    }

    public PortalProductDto? Product { get; private set; }

    public IReadOnlyList<PortalPlanDto> Plans { get; private set; } = [];

    public string? StatusMessage { get; private set; }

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
            Product = await _catalog.GetProductAsync(id, cancellationToken).ConfigureAwait(false);
            if (Product is null)
            {
                return NotFound();
            }

            Plans = await _catalog.ListPlansAsync(id, cancellationToken).ConfigureAwait(false);
        }
        catch (PortalApiException ex)
        {
            return HandleApiException(ex) ?? Page();
        }

        return Page();
    }

    public async Task<IActionResult> OnPostStartSubscriptionAsync(
        Guid productId,
        Guid planId,
        Guid priceId,
        bool startTrial,
        CancellationToken cancellationToken)
    {
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        string baseUrl = $"{Request.Scheme}://{Request.Host}";
        string successUrl = $"{baseUrl}/subscriptions/checkout-complete";
        string cancelUrl = $"{baseUrl}/products/{productId:D}";

        try
        {
            PortalCheckoutResultDto? result = await _commerce.CreateCheckoutAsync(
                    OrganizationId,
                    planId,
                    priceId,
                    startTrial,
                    successUrl,
                    cancelUrl,
                    cancellationToken)
                .ConfigureAwait(false);
            if (result is null)
            {
                ErrorMessage = "Checkout could not be started.";
                return await OnGetAsync(productId, cancellationToken).ConfigureAwait(false);
            }

            if (result.TrialStarted || string.IsNullOrWhiteSpace(result.CheckoutUrl))
            {
                return RedirectToPage("/Subscriptions/Index", new { trialStarted = 1 });
            }

            if (result.CheckoutUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                return Redirect(result.CheckoutUrl);
            }

            return Redirect(result.CheckoutUrl);
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
            return await OnGetAsync(productId, cancellationToken).ConfigureAwait(false);
        }
    }
}
