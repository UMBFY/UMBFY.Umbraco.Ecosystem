using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Finance.Dunning;

public class DetailsModel : PageModel
{
    private readonly IAdminApiClient _api;

    public DetailsModel(IAdminApiClient api) => _api = api;

    public AdminDunningSummaryDto? Detail { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? Banner { get; private set; }

    [BindProperty]
    public string? Reason { get; set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            Detail = await _api.GetFinanceDunningAsync(id, cancellationToken).ConfigureAwait(false);
            if (Detail is null)
            {
                return NotFound();
            }
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostCloseAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await _api.CloseFinanceDunningAsync(id, Reason, cancellationToken).ConfigureAwait(false);
            Banner = "Dunning case closed.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return await OnGetAsync(id, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostSuspendAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await _api.SuspendFinanceDunningAsync(id, cancellationToken).ConfigureAwait(false);
            Banner = "Entitlement suspended for non-payment.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return await OnGetAsync(id, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostRestoreAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            await _api.RestoreFinanceDunningAsync(id, cancellationToken).ConfigureAwait(false);
            Banner = "Entitlement restored.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return await OnGetAsync(id, cancellationToken).ConfigureAwait(false);
    }
}
