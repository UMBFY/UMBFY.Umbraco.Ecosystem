using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Installations;

public class DetailsModel : PageModel
{
    private readonly IAdminApiClient _api;

    public DetailsModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public AdminInstallationDetailDto? Detail { get; private set; }

    public string? ErrorMessage { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Detail = await _api.GetInstallationAsync(Id, cancellationToken).ConfigureAwait(false);
            if (Detail is null)
            {
                ErrorMessage = "Installation not found.";
            }
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
