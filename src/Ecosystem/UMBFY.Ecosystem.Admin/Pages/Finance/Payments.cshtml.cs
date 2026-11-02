using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Finance;

public class PaymentsModel : PageModel
{
    private readonly IAdminApiClient _api;

    public PaymentsModel(IAdminApiClient api) => _api = api;

    public IReadOnlyList<AdminPaymentSummaryDto> Items { get; private set; } = [];

    public string? ErrorMessage { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Items = await _api.ListFinancePaymentsAsync(0, 50, cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
