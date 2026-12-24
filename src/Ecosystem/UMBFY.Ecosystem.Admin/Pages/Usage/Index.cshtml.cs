using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Usage;

/// <summary>Which packages websites use: connected websites by licence, and anonymous statistics from sites that opted in.</summary>
public class IndexModel : PageModel
{
    private readonly IAdminApiClient _api;

    public IndexModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public int Days { get; set; } = 30;

    public AdminUsageSummaryDto? Summary { get; private set; }

    public AdminConnectedUsageDto? Connected { get; private set; }

    public string? ErrorMessage { get; private set; }

    public static IReadOnlyList<int> DayOptions { get; } = [7, 30, 90, 365];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Days = DayOptions.Contains(Days) ? Days : 30;
        try
        {
            Connected = await _api.GetConnectedUsageAsync(Days, cancellationToken).ConfigureAwait(false);
            Summary = await _api.GetUsageAsync(Days, cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    /// <summary>Share of active sites, for the bar width (0–100).</summary>
    public int Percent(int count) =>
        Summary is null || Summary.ActiveSites == 0 ? 0 : (int)Math.Round(100.0 * count / Summary.ActiveSites);
}
