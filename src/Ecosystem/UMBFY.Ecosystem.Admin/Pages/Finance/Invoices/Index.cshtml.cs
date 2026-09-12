using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Finance.Invoices;

public class IndexModel : PageModel
{
    private readonly IAdminApiClient _api;

    public IndexModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public string? Status { get; set; }

    public IReadOnlyList<AdminInvoiceSummaryDto> Items { get; private set; } = [];

    public string? ErrorMessage { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Items = await _api.ListFinanceInvoicesAsync(Status, 0, 100, cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
