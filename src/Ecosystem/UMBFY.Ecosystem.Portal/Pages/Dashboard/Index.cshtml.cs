using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Dashboard;

public class IndexModel : PortalPageModel
{
    private readonly IDashboardClient _dashboard;
    private readonly ICommerceClient _commerce;

    public IndexModel(
        PortalSession session,
        IOrganizationClient organizations,
        IDashboardClient dashboard,
        ICommerceClient commerce)
        : base(session, organizations)
    {
        _dashboard = dashboard;
        _commerce = commerce;
    }

    public PortalDashboardDto? Dashboard { get; private set; }

    public string? NextActionTitle { get; private set; }

    public string? NextActionDescription { get; private set; }

    public string? NextActionHref { get; private set; }

    public string NextActionKind { get; private set; } = "Healthy";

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
            Dashboard = await _dashboard.GetAsync(OrganizationId, cancellationToken).ConfigureAwait(false);
            if (Dashboard is null)
            {
                ErrorMessage = "Dashboard data was not found for this organization.";
            }
            else
            {
                IReadOnlyList<PortalEntitlementDto> entitlements = [];
                try
                {
                    entitlements = await _commerce.ListEntitlementsAsync(OrganizationId, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (PortalApiException)
                {
                    // Next-action can still be derived from dashboard fields alone.
                }

                ResolveNextAction(Dashboard, entitlements);
            }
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

    private void ResolveNextAction(
        PortalDashboardDto dashboard,
        IReadOnlyList<PortalEntitlementDto> entitlements)
    {
        // Priority: payment problem → connect site → activate → healthy
        if (dashboard.Metrics.PaymentAttentionCount > 0
            || dashboard.AttentionItems.Any(a =>
                string.Equals(a.Kind, "PaymentAttention", StringComparison.OrdinalIgnoreCase)))
        {
            NextActionKind = "Payment";
            NextActionTitle = "Fix a payment problem";
            NextActionDescription = "A subscription payment needs attention before licensing stays healthy.";
            NextActionHref = "/billing";
            return;
        }

        if (dashboard.Metrics.InstallationCount == 0
            || (dashboard.Onboarding is { HasRegisteredInstallation: false }))
        {
            NextActionKind = "Connect";
            NextActionTitle = "Connect your Umbraco site";
            NextActionDescription = "Install UMBFY Hub on your Umbraco site so packages and licenses can sync here.";
            NextActionHref = "/installations";
            return;
        }

        bool hasCapacity = entitlements.Any(e =>
            e.Status is "Active" or "Grace" or "Trial"
            && (e.Quantity ?? 0) > e.AssignedQuantity);

        bool needsActivation = hasCapacity
            || (dashboard.Onboarding is { HasActiveEntitlement: true, HasActiveLicense: false })
            || (dashboard.Onboarding is { HasAssignment: false, HasActiveEntitlement: true });

        if (needsActivation)
        {
            NextActionKind = "Activate";
            NextActionTitle = "Activate a package on a site";
            NextActionDescription = "You have available plan capacity. Activate it on a connected installation.";
            NextActionHref = "/licenses";
            return;
        }

        NextActionKind = "Healthy";
        NextActionTitle = "You're in good shape";
        NextActionDescription = "Sites are connected and licenses look healthy.";
        NextActionHref = null;
    }
}
