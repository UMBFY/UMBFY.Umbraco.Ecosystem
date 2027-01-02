using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Admin.Security;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Finance.Purchases;

public sealed class DetailsModel(IAdminApiClient api, AdminSession session) : PageModel
{
    public AdminPurchaseDetailDto? Item { get; private set; }
    public string? ErrorMessage { get; private set; }

    [TempData]
    public string? Banner { get; set; }

    [BindProperty]
    public string Reason { get; set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            Item = await api.GetFinancePurchaseAsync(id, cancellationToken).ConfigureAwait(false);
            return Item is null ? NotFound() : Page();
        }
        catch (AdminApiException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return NotFound();
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }
    }

    public async Task<IActionResult> OnPostRefundAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!session.CanMutateFinance)
        {
            return Forbid();
        }

        try
        {
            // Never accept a payment ID, amount, or provider reference from the form. Reload the
            // purchase-specific target, then delegate to the existing finance refund endpoint.
            Item = await api.GetFinancePurchaseAsync(id, cancellationToken).ConfigureAwait(false);
            if (Item is null)
            {
                return NotFound();
            }

            if (!Item.CanRequestFullRefund || Item.RefundPaymentId is not Guid paymentId
                || Item.FullRefundAmountMinor is not long amount || string.IsNullOrWhiteSpace(Reason)
                || Reason.Length > 512)
            {
                ErrorMessage = "A full purchase refund is not available, or the reason is missing or too long.";
                return Page();
            }

            AdminRefundSummaryDto? refund = await api.CreateFinanceRefundAsync(paymentId, amount, Reason.Trim(),
                cancellationToken).ConfigureAwait(false);
            Banner = refund is null ? "Refund request submitted. Review the ledger for confirmation."
                : $"Refund request: {refund.Status}. Access is revoked only on confirmed success.";
            return RedirectToPage(new { id });
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
            Item = null; // An ambiguous provider response must not leave a stale refund target on screen.
            return Page();
        }
    }
}
