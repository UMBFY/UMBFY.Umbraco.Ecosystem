using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Installations;

public class DetailsModel : PortalPageModel
{
    private readonly IInstallationClient _installations;
    private readonly ICommerceClient _commerce;
    private readonly ICatalogClient _catalog;

    public DetailsModel(
        PortalSession session,
        IOrganizationClient organizations,
        IInstallationClient installations,
        ICommerceClient commerce,
        ICatalogClient catalog)
        : base(session, organizations)
    {
        _installations = installations;
        _commerce = commerce;
        _catalog = catalog;
    }

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public PortalInstallationDto? Installation { get; private set; }
    public PortalInstallationUpdatesDto? Updates { get; private set; }
    public IReadOnlyList<PortalEntitlementDto> Entitlements { get; private set; } = [];
    public IReadOnlyDictionary<Guid, string> ProductPackageIds { get; private set; } =
        new Dictionary<Guid, string>();

    /// <summary>
    /// What an installed package that the organisation does not own yet can be bought as, keyed by
    /// package id.
    /// </summary>
    /// <remarks>
    /// The card had no branch for this. A package that was licensed showed its status and one that was
    /// owned but unassigned offered Activate, but a package nobody had bought showed "not activated on
    /// this site" and a Details link, which is a dead end at the exact moment someone wants to pay.
    /// </remarks>
    public IReadOnlyDictionary<string, PackagePurchaseOption> PurchasableByPackageId { get; private set; } =
        new Dictionary<string, PackagePurchaseOption>(StringComparer.OrdinalIgnoreCase);

    public string? Banner { get; private set; }
    public string ActiveTab { get; private set; } = "overview";

    public async Task<IActionResult> OnGetAsync(string? tab, CancellationToken cancellationToken)
    {
        ActiveTab = string.IsNullOrWhiteSpace(tab) ? "overview" : tab.Trim().ToLowerInvariant();
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null) return redirect;
        if (HasError) return Page();
        try
        {
            Installation = await _installations.GetAsync(OrganizationId, Id, cancellationToken).ConfigureAwait(false);
            if (Installation is null)
            {
                ErrorMessage = "Installation was not found or you do not have access.";
            }
            else if (ActiveTab is "updates" or "packages")
            {
                Updates = await _installations
                    .GetUpdatesAsync(OrganizationId, Id, cancellationToken)
                    .ConfigureAwait(false);
                if (ActiveTab == "packages")
                {
                    Entitlements = await _commerce.ListEntitlementsAsync(OrganizationId, cancellationToken)
                        .ConfigureAwait(false);
                    IReadOnlyList<PortalProductDto> products = await _catalog
                        .ListProductsAsync(cancellationToken)
                        .ConfigureAwait(false);
                    ProductPackageIds = products
                        .Where(p => p.Id != Guid.Empty && !string.IsNullOrWhiteSpace(p.PackageId))
                        .GroupBy(p => p.Id)
                        .ToDictionary(g => g.Key, g => g.First().PackageId!);
                    PurchasableByPackageId = await LoadPurchaseOptionsAsync(products, cancellationToken)
                        .ConfigureAwait(false);
                }
            }
        }
        catch (PortalApiException ex)
        {
            IActionResult? handled = HandleApiException(ex);
            if (handled is not null) return handled;
        }
        return Page();
    }

    /// <summary>
    /// Works out what each installed package that is neither licensed nor already owned can be bought
    /// as, so the card can offer it instead of reporting a dead end.
    /// </summary>
    /// <remarks>
    /// Plans are fetched only for the packages that need them. A site typically has one or two
    /// unlicensed packages, so this is a couple of calls rather than one per installed package, and it
    /// needs no new endpoint: ListPlansAsync already returns each plan with its active prices, its
    /// features and its capabilities.
    /// </remarks>
    private async Task<IReadOnlyDictionary<string, PackagePurchaseOption>> LoadPurchaseOptionsAsync(
        IReadOnlyList<PortalProductDto> products,
        CancellationToken cancellationToken)
    {
        if (Installation is null)
        {
            return new Dictionary<string, PackagePurchaseOption>(StringComparer.OrdinalIgnoreCase);
        }

        Dictionary<string, PortalProductDto> productsByPackage = products
            .Where(p => !string.IsNullOrWhiteSpace(p.PackageId))
            .GroupBy(p => p.PackageId!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var options = new Dictionary<string, PackagePurchaseOption>(StringComparer.OrdinalIgnoreCase);
        foreach (PortalInstallationPackageDto package in Installation.Packages)
        {
            if (string.IsNullOrWhiteSpace(package.PackageId)
                || IsLicensed(package)
                || FindActivatableEntitlement(package.PackageId) is not null
                || !productsByPackage.TryGetValue(package.PackageId, out PortalProductDto? product))
            {
                continue;
            }

            IReadOnlyList<PortalPlanDto> plans = await _catalog
                .ListPlansAsync(product.Id, cancellationToken)
                .ConfigureAwait(false);

            // A plan with no active price cannot be checked out, so offering it would only produce a
            // failure after the click.
            List<PortalPlanDto> sellable = plans.Where(p => p.CanCheckout).ToList();
            if (sellable.Count == 0)
            {
                continue;
            }

            options[package.PackageId] = new PackagePurchaseOption(
                product.Id,
                product.Name,
                sellable);
        }

        return options;
    }

    private static bool IsLicensed(PortalInstallationPackageDto package) =>
        !string.IsNullOrWhiteSpace(package.LicenseHumanStatus)
        && package.LicenseHumanStatus is "Active" or "Trial" or "Grace" or "ExpiringSoon";

    /// <summary>
    /// Buys a plan for a package straight from its card, without a detour through the product page.
    /// </summary>
    /// <remarks>
    /// The customer is already looking at the site that needs the licence, so returning them here
    /// after checkout is what they expect — and the entitlement can then be activated on this very
    /// installation in one more click.
    /// </remarks>
    public async Task<IActionResult> OnPostBuyAsync(
        Guid planId,
        Guid priceId,
        CancellationToken cancellationToken)
    {
        ActiveTab = "packages";
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        string baseUrl = $"{Request.Scheme}://{Request.Host}";
        if (HasError)
        {
            return Page();
        }

        string here = $"{baseUrl}/installations/{Id:D}?tab=packages";
        string success = $"{baseUrl}/subscriptions/checkout-complete?installationId={Id:D}";

        try
        {
            PortalCheckoutResultDto? result = await _commerce
                .CreateCheckoutAsync(
                    OrganizationId,
                    planId,
                    priceId,
                    startTrial: false,
                    successUrl: success,
                    cancelUrl: here,
                    cancellationToken)
                .ConfigureAwait(false);

            if (result is null)
            {
                ErrorMessage = "Checkout could not be started.";
            }
            else if (result.PurchaseId is not null && string.IsNullOrWhiteSpace(result.CheckoutUrl))
            {
                ErrorMessage = "Checkout did not return a payment page. Review your plans before trying again.";
            }
            else if (result.TrialStarted || string.IsNullOrWhiteSpace(result.CheckoutUrl))
            {
                // A plan that costs nothing, or a trial, needs no payment page: the entitlement
                // already exists and only wants assigning to this site.
                Banner = "Licence added to your organisation. Activate it on this site below.";
            }
            else
            {
                return Redirect(result.CheckoutUrl);
            }
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return await OnGetAsync("packages", cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostActivateAsync(
        Guid entitlementId,
        CancellationToken cancellationToken)
    {
        ActiveTab = "packages";
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        try
        {
            await _commerce.AssignEntitlementAsync(OrganizationId, entitlementId, Id, cancellationToken)
                .ConfigureAwait(false);
            Banner = "Package activated on this site.";
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return await OnGetAsync("packages", cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Finds an entitlement with available site capacity that can activate <paramref name="packageId"/>.
    /// </summary>
    public PortalEntitlementDto? FindActivatableEntitlement(string packageId)
    {
        if (string.IsNullOrWhiteSpace(packageId) || Installation is null)
        {
            return null;
        }

        bool alreadyLicensed = Installation.Packages.Any(p =>
            string.Equals(p.PackageId, packageId, StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(p.LicenseHumanStatus)
            && p.LicenseHumanStatus is "Active" or "Trial" or "Grace" or "ExpiringSoon");

        if (alreadyLicensed)
        {
            return null;
        }

        return Entitlements.FirstOrDefault(e =>
            e.Status is "Active" or "Grace" or "Trial"
            && e.HasFreeCapacity
            && e.Assignments.All(a => a.InstallationId != Id)
            && MatchesPackage(e, packageId));
    }

    private bool MatchesPackage(PortalEntitlementDto entitlement, string packageId)
    {
        if (entitlement.ProductId is Guid productId
            && ProductPackageIds.TryGetValue(productId, out string? mapped)
            && string.Equals(mapped, packageId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(entitlement.FeatureKey, packageId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Soft match for known product codes vs NuGet package ids.
        string haystack = $"{entitlement.FeatureKey} {entitlement.ProductName}";
        return packageId.Contains("ContentGuard", StringComparison.OrdinalIgnoreCase)
               && haystack.Contains("ContentGuard", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// What an unlicensed installed package can be bought as, ready for the card to render.
/// </summary>
/// <remarks>
/// A product with one sellable plan can go straight to checkout, because there is nothing for the
/// customer to decide. With several, the card has to ask which one rather than choose on their
/// behalf — landing someone in Professional checkout when they wanted Agency is worse than an extra
/// click.
/// </remarks>
public sealed record PackagePurchaseOption(
    Guid ProductId,
    string ProductName,
    IReadOnlyList<PortalPlanDto> Plans)
{
    /// <summary>The single plan, when there is nothing to choose between.</summary>
    public PortalPlanDto? OnlyPlan => Plans.Count == 1 ? Plans[0] : null;

    /// <summary>
    /// A plan that costs nothing. Free is modelled as a price of zero rather than a flag, so this is
    /// simply the cheapest price being zero.
    /// </summary>
    public PortalPlanDto? FreePlan => Plans.FirstOrDefault(p => CheapestMinorUnits(p) == 0);

    /// <summary>The lowest price across every sellable plan, for the "from" hint on the card.</summary>
    public PortalPriceDto? CheapestPrice => Plans
        .SelectMany(p => p.CheckoutPrices)
        .OrderBy(p => p.AmountMinorUnits)
        .FirstOrDefault();

    private static long CheapestMinorUnits(PortalPlanDto plan) =>
        plan.CheckoutPrices.Count == 0 ? long.MaxValue : plan.CheckoutPrices.Min(p => p.AmountMinorUnits);
}
