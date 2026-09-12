using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Finance;

public class DunningDetailsModel : PageModel
{
    private readonly IAdminApiClient _api;

    public DunningDetailsModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public AdminDunningSummaryDto? Item { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? Banner { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Item = await _api.GetFinanceDunningAsync(Id, cancellationToken).ConfigureAwait(false);
            if (Item is null)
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

    public async Task<IActionResult> OnPostCloseAsync(string? reason, CancellationToken cancellationToken)
    {
        try
        {
            await _api.CloseFinanceDunningAsync(Id, reason, cancellationToken).ConfigureAwait(false);
            Banner = "Dunning case closed.";
            Item = await _api.GetFinanceDunningAsync(Id, cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return Page();
    }
}
