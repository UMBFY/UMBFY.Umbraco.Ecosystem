using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Commerce.Subscriptions;

public class DetailsModel : PageModel
{
    private readonly IAdminApiClient _api;

    public DetailsModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public AdminSubscriptionSummaryDto? Item { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? Message { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Item = await _api.GetSubscriptionAsync(Id, cancellationToken).ConfigureAwait(false);
            if (Item is null)
            {
                ErrorMessage = "Subscription not found.";
            }
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public async Task<IActionResult> OnPostReconcileAsync(string? reason, CancellationToken cancellationToken)
    {
        try
        {
            await _api.ReconcileSubscriptionsAsync(Id, reason, cancellationToken).ConfigureAwait(false);
            Message = "Reconciliation requested.";
            Item = await _api.GetSubscriptionAsync(Id, cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return Page();
    }
}
