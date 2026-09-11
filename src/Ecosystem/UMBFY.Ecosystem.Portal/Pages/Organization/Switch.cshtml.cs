using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Organization;

public class SwitchModel : PortalPageModel
{
    public SwitchModel(PortalSession session, IOrganizationClient organizations)
        : base(session, organizations)
    {
    }

    public IActionResult OnGet() => RedirectToPage("/Dashboard/Index");

    public async Task<IActionResult> OnPostAsync(Guid organizationId, string? returnUrl, CancellationToken cancellationToken)
    {
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null) return redirect;

        if (AvailableOrganizations.Any(o => o.Id == organizationId))
        {
            Session.SetActiveOrganization(organizationId);
        }

        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToPage("/Dashboard/Index");
    }
}
