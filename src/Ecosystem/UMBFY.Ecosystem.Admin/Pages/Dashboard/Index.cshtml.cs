using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Dashboard;

public class IndexModel : PageModel
{
    private readonly IAdminApiClient _api;

    public IndexModel(IAdminApiClient api)
    {
        _api = api;
    }

    public AdminDashboardDto? Dashboard { get; private set; }

    public string? ErrorMessage { get; private set; }

    public static string? AttentionHref(string? targetType) => targetType switch
    {
        "Subscription" => "/commerce/subscriptions",
        "Installation" => "/installations",
        "Support" => "/support",
        "Package" => "/releases",
        "Organization" => "/organizations",
        _ => null,
    };

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Dashboard = await _api.GetDashboardAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
