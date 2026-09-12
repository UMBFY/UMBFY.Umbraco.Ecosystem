using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Installations;

public class IndexModel : PageModel
{
    private readonly IAdminApiClient _api;

    public IndexModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public string? Query { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Health { get; set; }

    [BindProperty(SupportsGet = true, Name = "environment")]
    public string? EnvironmentFilter { get; set; }

    public AdminPagedResultDto<AdminInstallationSummaryDto>? PageData { get; private set; }

    public string? ErrorMessage { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            PageData = await _api
                .ListInstallationsAsync(Health, EnvironmentFilter, Query, 0, 50, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
