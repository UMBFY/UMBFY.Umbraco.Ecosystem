using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Installations;

public class DetailsModel : PortalPageModel
{
    private readonly IInstallationClient _installations;

    public DetailsModel(PortalSession session, IOrganizationClient organizations, IInstallationClient installations)
        : base(session, organizations) => _installations = installations;

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public PortalInstallationDto? Installation { get; private set; }
    public PortalInstallationUpdatesDto? Updates { get; private set; }
    public string ActiveTab { get; private set; } = "overview";

    public async Task<IActionResult> OnGetAsync(string? tab, CancellationToken cancellationToken)
    {
        ActiveTab = string.IsNullOrWhiteSpace(tab) ? "overview" : tab.Trim().ToLowerInvariant();
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null) return redirect;
        if (HasError) return Page();
        try
        {
            Installation = await _installations.GetAsync(OrganizationId, Id, cancellationToken).ConfigureAwait(false);
            if (Installation is null)
            {
                ErrorMessage = "Installation was not found or you do not have access.";
            }
            else if (ActiveTab is "updates" or "packages")
            {
                Updates = await _installations
                    .GetUpdatesAsync(OrganizationId, Id, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (PortalApiException ex)
        {
            IActionResult? handled = HandleApiException(ex);
            if (handled is not null) return handled;
        }
        return Page();
    }
}
