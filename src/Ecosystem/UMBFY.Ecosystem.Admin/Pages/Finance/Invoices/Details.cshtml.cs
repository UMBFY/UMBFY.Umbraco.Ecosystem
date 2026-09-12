using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Finance.Invoices;

public class DetailsModel : PageModel
{
    private readonly IAdminApiClient _api;

    public DetailsModel(IAdminApiClient api) => _api = api;

    public AdminInvoiceDetailDto? Detail { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? Banner { get; private set; }

    [BindProperty]
    public long AmountMinor { get; set; }

    [BindProperty]
    public string Reason { get; set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            Detail = await _api.GetFinanceInvoiceAsync(id, cancellationToken).ConfigureAwait(false);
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

    public async Task<IActionResult> OnPostRefundAsync(Guid id, Guid paymentId, CancellationToken cancellationToken)
    {
        try
        {
            await _api.CreateFinanceRefundAsync(paymentId, AmountMinor, Reason, cancellationToken).ConfigureAwait(false);
            Banner = "Refund submitted.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return await OnGetAsync(id, cancellationToken).ConfigureAwait(false);
    }
}
