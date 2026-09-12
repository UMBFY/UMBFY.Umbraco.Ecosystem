using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Finance.CreditNotes;

public class IndexModel : PageModel
{
    private readonly IAdminApiClient _api;

    public IndexModel(IAdminApiClient api) => _api = api;

    public IReadOnlyList<CreditNoteSummaryDto> Items { get; private set; } = [];

    public string? ErrorMessage { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Items = await _api.ListFinanceCreditNotesAsync(0, 100, cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
