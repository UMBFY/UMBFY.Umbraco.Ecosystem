using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Installations;

public class IndexModel : PortalPageModel
{
    private readonly IInstallationClient _installations;

    public IndexModel(PortalSession session, IOrganizationClient organizations, IInstallationClient installations)
        : base(session, organizations) => _installations = installations;

    public IReadOnlyList<PortalInstallationDto> Installations { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null) return redirect;
        if (HasError) return Page();
        try
        {
            Installations = await _installations.ListAsync(OrganizationId, cancellationToken).ConfigureAwait(false);
        }
        catch (PortalApiException ex)
        {
            IActionResult? handled = HandleApiException(ex);
            if (handled is not null) return handled;
        }
        return Page();
    }
}
