using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Dashboard;

public class IndexModel : PortalPageModel
{
    private readonly IDashboardClient _dashboard;

    public IndexModel(PortalSession session, IOrganizationClient organizations, IDashboardClient dashboard)
        : base(session, organizations)
    {
        _dashboard = dashboard;
    }

    public PortalDashboardDto? Dashboard { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null)
        {
            return redirect;
        }

        if (HasError)
        {
            return Page();
        }

        try
        {
            Dashboard = await _dashboard.GetAsync(OrganizationId, cancellationToken).ConfigureAwait(false);
            if (Dashboard is null)
            {
                ErrorMessage = "Dashboard data was not found for this organization.";
            }
        }
        catch (PortalApiException ex)
        {
            IActionResult? handled = HandleApiException(ex);
            if (handled is not null)
            {
                return handled;
            }
        }

        return Page();
    }
}
