using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Organization;

public class IndexModel : PortalPageModel
{
    public IndexModel(PortalSession session, IOrganizationClient organizations)
        : base(session, organizations)
    {
    }

    public PortalOrganizationDto? Organization { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null) return redirect;
        if (HasError) return Page();

        try
        {
            Organization = await Organizations.GetAsync(OrganizationId, cancellationToken).ConfigureAwait(false);
            if (Organization is null) ErrorMessage = "Organization was not found.";
        }
        catch (PortalApiException ex)
        {
            IActionResult? handled = HandleApiException(ex);
            if (handled is not null) return handled;
        }

        return Page();
    }
}
