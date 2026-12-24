using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Packages;

public class DetailsModel : PortalPageModel
{
    private readonly IPackageClient _packages;
    private readonly ICatalogClient _catalog;
    private readonly ICommerceClient _commerce;
    private readonly IInstallationClient _installations;

    public DetailsModel(
        PortalSession session,
        IOrganizationClient organizations,
        IPackageClient packages,
        ICatalogClient catalog,
        ICommerceClient commerce,
        IInstallationClient installations)
        : base(session, organizations)
    {
        _packages = packages;
        _catalog = catalog;
        _commerce = commerce;
        _installations = installations;
    }

    [BindProperty(SupportsGet = true)]
    public string PackageId { get; set; } = string.Empty;

    public PortalPackageDto? Package { get; private set; }

    public PortalProductDto? Product { get; private set; }

    public IReadOnlyList<PortalPackageReleaseDto> Releases { get; private set; } = [];

    public IReadOnlyList<PortalInstallationDto> MatchingInstallations { get; private set; } = [];

    public PortalEntitlementDto? ActivatableEntitlement { get; private set; }

    public PortalInstallationDto? ActivationTarget { get; private set; }

    public PortalEntitlementDto? CurrentEntitlement { get; private set; }

    /// <summary>Buy | Activate | HowToInstall | Manage | Unavailable</summary>
    public string PrimaryAction { get; private set; } = "Buy";

    public string? StatusMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null)
        {
            return redirect;
        }

        if (HasError)
        {
            return Page();
        }

        try
        {
            Package = await _packages.GetAsync(OrganizationId, PackageId, cancellationToken).ConfigureAwait(false);
            if (Package is null)
            {
                ErrorMessage = "Package was not found for this organization.";
                return Page();
            }

            Releases = await _packages
                .ListReleasesAsync(OrganizationId, PackageId, cancellationToken)
                .ConfigureAwait(false);

            IReadOnlyList<PortalProductDto> products = await _catalog.ListProductsAsync(cancellationToken)
                .ConfigureAwait(false);
            Product = products.FirstOrDefault(p =>
                !string.IsNullOrWhiteSpace(p.PackageId)
                && string.Equals(p.PackageId, Package.PackageId, StringComparison.OrdinalIgnoreCase));

            IReadOnlyList<PortalInstallationDto> installations = await _installations
                .ListAsync(OrganizationId, cancellationToken)
                .ConfigureAwait(false);
            MatchingInstallations = installations
                .Where(i => i.Packages.Any(p =>
                    string.Equals(p.PackageId, Package.PackageId, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            IReadOnlyList<PortalEntitlementDto> entitlements = await _commerce
                .ListEntitlementsAsync(OrganizationId, cancellationToken)
                .ConfigureAwait(false);

            if (Product is not null)
            {
                // A bought plan first; the free one only when there is no other.
                CurrentEntitlement = entitlements
                    .Where(e => e.ProductId == Product.Id && e.Status is "Active" or "Grace" or "Trial")
                    .OrderBy(e => e.IsFreePlan)
                    .FirstOrDefault();

                ActivatableEntitlement = entitlements.FirstOrDefault(e =>
                    e.ProductId == Product.Id
                    && e.Status is "Active" or "Grace" or "Trial"
                    && e.HasFreeCapacity);
            }

            ResolveContextualAction();
        }
        catch (PortalApiException ex)
        {
            var h = HandleApiException(ex);
            if (h is not null)
            {
                return h;
            }
        }

        return Page();
    }

    public async Task<IActionResult> OnPostActivateAsync(
        Guid entitlementId,
        Guid installationId,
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
            StatusMessage = "Activated on your connected site. The Hub will refresh the license shortly.";
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return await OnGetAsync(cancellationToken).ConfigureAwait(false);
    }

    private void ResolveContextualAction()
    {
        if (Package is null)
        {
            PrimaryAction = "Unavailable";
            return;
        }

        if (Product is null)
        {
            PrimaryAction = Package.HasLicense ? "Manage" : "Unavailable";
            return;
        }

        if (ActivatableEntitlement is not null && MatchingInstallations.Count > 0)
        {
            PortalInstallationDto? target = MatchingInstallations.FirstOrDefault(i =>
                ActivatableEntitlement.Assignments.All(a => a.InstallationId != i.Id))
                ?? MatchingInstallations.FirstOrDefault(i =>
                    i.Packages.Any(p =>
                        string.Equals(p.PackageId, Package.PackageId, StringComparison.OrdinalIgnoreCase)
                        && (string.IsNullOrWhiteSpace(p.LicenseHumanStatus)
                            || p.LicenseHumanStatus is not ("Active" or "Trial" or "Grace" or "ExpiringSoon"))));

            if (target is not null)
            {
                PrimaryAction = "Activate";
                ActivationTarget = target;
                return;
            }
        }

        if (CurrentEntitlement is { IsFreePlan: true })
        {
            PrimaryAction = "Upgrade";
            return;
        }

        if (CurrentEntitlement is not null || Package.HasLicense)
        {
            if (!Package.Installed && MatchingInstallations.Count == 0)
            {
                PrimaryAction = "HowToInstall";
                return;
            }

            PrimaryAction = "Manage";
            return;
        }

        PrimaryAction = "Buy";
    }
}
