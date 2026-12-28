using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Admin.Security;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Licensing;

/// <summary>
/// Gives an organization an entitlement directly, with no payment provider involved.
/// </summary>
/// <remarks>
/// Checkout always resolves a payment provider, and the only implemented ones are Stripe and Test —
/// the latter refused in Production. Without this screen an operator can only put an organization on
/// a plan by having the customer buy it, which needs live Stripe keys, or by starting a trial that
/// expires. This covers invoiced deals, comped partners and licensing UMBFY's own sites.
/// </remarks>
public class GrantModel : PageModel
{
    private readonly IAdminApiClient _api;
    private readonly AdminSession _session;

    public GrantModel(IAdminApiClient api, AdminSession session)
    {
        _api = api;
        _session = session;
    }

    public IReadOnlyList<AdminOrganizationSummaryDto> Organizations { get; private set; } = [];

    /// <summary>Active plans of active products, the only ones that can be granted.</summary>
    public IReadOnlyList<PlanChoice> Plans { get; private set; } = [];

    public AdminGrantedEntitlementDto? JustGranted { get; private set; }

    public string? ErrorMessage { get; private set; }

    public bool CanGrant => _session.CanMutateFinance;

    [BindProperty]
    public Guid OrganizationId { get; set; }

    [BindProperty]
    public Guid PlanId { get; set; }

    /// <summary>Blank grants it open-ended, which is what an internal or perpetual deal wants.</summary>
    [BindProperty]
    public DateTime? ValidUntilUtc { get; set; }

    [BindProperty]
    public string? Reason { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!CanGrant)
        {
            return Forbid();
        }

        if (OrganizationId == Guid.Empty || PlanId == Guid.Empty)
        {
            ErrorMessage = "Choose an organization and a plan.";
            await LoadAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        try
        {
            JustGranted = await _api
                .GrantEntitlementAsync(
                    new AdminGrantEntitlementRequest
                    {
                        OrganizationId = OrganizationId,
                        PlanId = PlanId,
                        ValidUntilUtc = ValidUntilUtc is { } until
                            ? new DateTimeOffset(DateTime.SpecifyKind(until, DateTimeKind.Utc))
                            : null,
                        Reason = string.IsNullOrWhiteSpace(Reason) ? null : Reason.Trim(),
                    },
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            // A dropdown, so one page is enough; a tenant with more organizations than this wants a
            // search box rather than a longer list.
            AdminPagedResultDto<AdminOrganizationSummaryDto>? organizations = await _api
                .ListOrganizationsAsync(query: null, skip: 0, take: 200, cancellationToken)
                .ConfigureAwait(false);
            Organizations = organizations?.Items ?? [];

            List<PlanChoice> plans = [];
            foreach (AdminProductSummaryDto product in await _api.ListProductsAsync(cancellationToken).ConfigureAwait(false))
            {
                AdminProductDetailDto? detail = await _api.GetProductAsync(product.Id, cancellationToken).ConfigureAwait(false);
                if (detail is null || !string.Equals(detail.Status, "Active", StringComparison.Ordinal))
                {
                    continue;
                }

                plans.AddRange(detail.Plans
                    // Free plans reach connected websites by themselves.
                    .Where(plan => string.Equals(plan.Status, "Active", StringComparison.Ordinal)
                        && !string.Equals(plan.BillingType, "Free", StringComparison.Ordinal))
                    .Select(plan => new PlanChoice(
                        plan.Id,
                        detail.Name,
                        plan.Name,
                        plan.InstallationLimit)));
            }

            Plans = plans;
        }
        catch (AdminApiException ex)
        {
            ErrorMessage ??= ex.Message;
        }
    }

    public sealed record PlanChoice(Guid PlanId, string ProductName, string PlanName, int InstallationLimit);
}
