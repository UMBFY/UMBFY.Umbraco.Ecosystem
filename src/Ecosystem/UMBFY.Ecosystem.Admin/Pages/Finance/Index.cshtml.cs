using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Finance;

public class IndexModel : PageModel
{
    private readonly IAdminApiClient _api;

    public IndexModel(IAdminApiClient api) => _api = api;

    public AdminFinanceOverviewDto? Overview { get; private set; }

    public IReadOnlyList<AdminDunningSummaryDto> OpenDunning { get; private set; } = [];

    public string? ErrorMessage { get; private set; }

    public string? Banner { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Overview = await _api.GetFinanceOverviewAsync(cancellationToken).ConfigureAwait(false);
            var dunning = await _api.ListFinanceDunningAsync(null, 0, 50, cancellationToken).ConfigureAwait(false);
            OpenDunning = dunning
                .Where(x => x.Status is "Open" or "Retrying" or "Grace")
                .Take(20)
                .ToList();
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public async Task<IActionResult> OnPostReconcileAsync(CancellationToken cancellationToken)
    {
        try
        {
            BillingReconciliationReportDto? report = await _api.RunFinanceReconciliationAsync(cancellationToken)
                .ConfigureAwait(false);
            Banner = report is null
                ? "Reconciliation completed."
                : "Reconciliation inspected " + report.InspectedInvoices + " invoices, repaired " + report.RepairedCount + ".";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await OnGetAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }
}
