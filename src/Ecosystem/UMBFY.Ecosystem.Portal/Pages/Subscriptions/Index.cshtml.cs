using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Subscriptions;

public class IndexModel : PortalPageModel
{
    private readonly ICommerceClient _commerce;

    public IndexModel(PortalSession session, IOrganizationClient organizations, ICommerceClient commerce)
        : base(session, organizations)
    {
        _commerce = commerce;
    }

    public IReadOnlyList<PortalSubscriptionDto> Subscriptions { get; private set; } = [];

    public IReadOnlyList<PortalEntitlementDto> PurchasedLicenses { get; private set; } = [];

    public string? Banner { get; private set; }

    public async Task<IActionResult> OnGetAsync(int? trialStarted, string? checkout, CancellationToken cancellationToken)
    {
        if (trialStarted == 1)
        {
            Banner = "Trial started. Assign an installation from Licenses to activate a license.";
        }
        else if (string.Equals(checkout, "success", StringComparison.OrdinalIgnoreCase))
        {
            Banner = "Checkout submitted. Access becomes available only after payment confirmation.";
        }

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
            Subscriptions = await _commerce.ListSubscriptionsAsync(OrganizationId, cancellationToken)
                .ConfigureAwait(false);
            PurchasedLicenses = PurchasedLicenseHistory.FromEntitlements(
                await _commerce.ListEntitlementsAsync(OrganizationId, cancellationToken).ConfigureAwait(false));
        }
        catch (PortalApiException ex)
        {
            return HandleApiException(ex) ?? Page();
        }

        return Page();
    }

    public async Task<IActionResult> OnPostCancelAsync(Guid subscriptionId, CancellationToken cancellationToken)
    {
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        try
        {
            await _commerce.CancelSubscriptionAsync(OrganizationId, subscriptionId, cancelAtPeriodEnd: true, cancellationToken)
                .ConfigureAwait(false);
            Banner = "Cancellation scheduled at period end.";
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return await OnGetAsync(null, null, cancellationToken).ConfigureAwait(false);
    }
}
