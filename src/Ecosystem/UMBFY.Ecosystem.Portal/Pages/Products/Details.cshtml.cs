using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Products;

public class DetailsModel : PortalPageModel
{
    private readonly ICatalogClient _catalog;
    private readonly ICommerceClient _commerce;
    private readonly IInstallationClient _installations;

    public DetailsModel(
        PortalSession session,
        IOrganizationClient organizations,
        ICatalogClient catalog,
        ICommerceClient commerce,
        IInstallationClient installations)
        : base(session, organizations)
    {
        _catalog = catalog;
        _commerce = commerce;
        _installations = installations;
    }

    public PortalProductDto? Product { get; private set; }

    public IReadOnlyList<PortalPlanDto> Plans { get; private set; } = [];

    public IReadOnlyList<PortalSubscriptionDto> Subscriptions { get; private set; } = [];

    public IReadOnlyList<PortalEntitlementDto> Entitlements { get; private set; } = [];

    public IReadOnlyList<PortalInstallationDto> Installations { get; private set; } = [];

    public string? StatusMessage { get; private set; }

    public string PrimaryAction { get; private set; } = "Buy";

    public PortalEntitlementDto? ActivatableEntitlement { get; private set; }

    public PortalInstallationDto? ActivationTarget { get; private set; }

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

            // Free first, then from cheap to expensive; plans without a price ("Custom") last.
            Plans = (await _catalog.ListPlansAsync(id, cancellationToken).ConfigureAwait(false))
                .OrderByDescending(p => p.IsFree)
                .ThenBy(p => p.CheckoutPrices.Count == 0 ? long.MaxValue : p.CheckoutPrices.Min(x => x.AmountMinorUnits))
                .ToList();
            Subscriptions = await _commerce.ListSubscriptionsAsync(OrganizationId, cancellationToken)
                .ConfigureAwait(false);
            Entitlements = await _commerce.ListEntitlementsAsync(OrganizationId, cancellationToken)
                .ConfigureAwait(false);
            Installations = await _installations.ListAsync(OrganizationId, cancellationToken)
                .ConfigureAwait(false);
            ResolveContextualAction();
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

        if (HasError)
        {
            return Page();
        }

        string baseUrl = $"{Request.Scheme}://{Request.Host}";
        string successUrl = $"{baseUrl}/subscriptions/checkout-complete";
        string cancelUrl = $"{baseUrl}/products/{productId:D}";

        try
        {
            PortalPlanDto? selected = (await _catalog.ListPlansAsync(productId, cancellationToken).ConfigureAwait(false))
                .FirstOrDefault(p => p.Id == planId);
            PortalPriceDto? price = selected?.Prices.FirstOrDefault(p => p.Id == priceId);
            if (selected is null || price is null || !selected.CanCheckout || (startTrial && !selected.CanStartTrial)
                || (selected.IsPerpetualPurchase && (price.BillingInterval != "None" || price.AmountMinorUnits <= 0)))
            {
                ErrorMessage = "The selected plan or price is not available for this checkout.";
                return await OnGetAsync(productId, cancellationToken).ConfigureAwait(false);
            }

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

            if (result.TrialStarted)
            {
                return RedirectToPage("/Subscriptions/Index", new { trialStarted = 1 });
            }

            if (string.IsNullOrWhiteSpace(result.CheckoutUrl))
            {
                ErrorMessage = "Checkout did not return a payment page. Review your plans before trying again.";
                return await OnGetAsync(productId, cancellationToken).ConfigureAwait(false);
            }

            return Redirect(result.CheckoutUrl);
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
            return await OnGetAsync(productId, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<IActionResult> OnPostActivateAsync(
        Guid entitlementId,
        Guid installationId,
        Guid productId,
        CancellationToken cancellationToken)
    {
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        try
        {
            await _commerce.AssignEntitlementAsync(OrganizationId, entitlementId, installationId, cancellationToken)
                .ConfigureAwait(false);
            StatusMessage = "Activated on your connected site.";
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return await OnGetAsync(productId, cancellationToken).ConfigureAwait(false);
    }

    private void ResolveContextualAction()
    {
        if (Product is null)
        {
            PrimaryAction = "Buy";
            return;
        }

        bool hasSubscription = Subscriptions.Any(s =>
            s.ProductId == Product.Id
            && s.Status is "Active" or "Trialing" or "PastDue" or "Grace");

        PortalEntitlementDto? entitlement = Entitlements.FirstOrDefault(e =>
            e.ProductId == Product.Id
            && e.Status is "Active" or "Grace" or "Trial"
            && e.HasFreeCapacity);

        if (entitlement is not null && Installations.Count > 0)
        {
            // Prefer an installation that reports this package and is not yet licensed.
            string? packageId = Product.PackageId;
            PortalInstallationDto? target = Installations.FirstOrDefault(i =>
                !string.IsNullOrWhiteSpace(packageId)
                && i.Packages.Any(p =>
                    string.Equals(p.PackageId, packageId, StringComparison.OrdinalIgnoreCase)
                    && (string.IsNullOrWhiteSpace(p.LicenseHumanStatus)
                        || p.LicenseHumanStatus is not ("Active" or "Trial" or "Grace" or "ExpiringSoon"))))
                ?? Installations.FirstOrDefault(i =>
                    entitlement.Assignments.All(a => a.InstallationId != i.Id));

            if (target is not null)
            {
                PrimaryAction = "Activate";
                ActivatableEntitlement = entitlement;
                ActivationTarget = target;
                return;
            }
        }

        if (hasSubscription || Entitlements.Any(e => e.ProductId == Product.Id && !e.IsFreePlan && e.IsActive))
        {
            PrimaryAction = "Manage";
            return;
        }

        PrimaryAction = "Buy";
    }
}
