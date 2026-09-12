using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Finance;

public class RefundModel : PageModel
{
    private readonly IAdminApiClient _api;

    public RefundModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public Guid PaymentId { get; set; }

    [BindProperty]
    public long AmountMinor { get; set; }

    [BindProperty]
    public string Reason { get; set; } = string.Empty;

    public string? ErrorMessage { get; private set; }

    public string? Banner { get; private set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        try
        {
            AdminRefundSummaryDto? refund = await _api
                .CreateFinanceRefundAsync(PaymentId, AmountMinor, Reason, cancellationToken)
                .ConfigureAwait(false);
            Banner = refund is null
                ? "Refund submitted."
                : $"Refund {refund.Id} status {refund.Status}.";
            return RedirectToPage("/Finance/Refunds/Index");
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }
    }
}
