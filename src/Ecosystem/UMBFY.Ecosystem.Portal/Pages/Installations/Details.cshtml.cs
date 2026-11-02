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
            && (e.Quantity ?? 0) > e.AssignedQuantity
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
