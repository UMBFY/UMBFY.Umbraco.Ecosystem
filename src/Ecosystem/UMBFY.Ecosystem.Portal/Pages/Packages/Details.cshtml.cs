using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Packages;

public class DetailsModel : PortalPageModel
{
    private readonly IPackageClient _packages;
    public DetailsModel(PortalSession session, IOrganizationClient organizations, IPackageClient packages)
        : base(session, organizations) => _packages = packages;

    [BindProperty(SupportsGet = true)]
    public string PackageId { get; set; } = string.Empty;

    public PortalPackageDto? Package { get; private set; }

    public IReadOnlyList<PortalPackageReleaseDto> Releases { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null) return redirect;
        if (HasError) return Page();
        try
        {
            Package = await _packages.GetAsync(OrganizationId, PackageId, cancellationToken).ConfigureAwait(false);
            if (Package is null)
            {
                ErrorMessage = "Package was not found for this organization.";
            }
            else
            {
                Releases = await _packages
                    .ListReleasesAsync(OrganizationId, PackageId, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (PortalApiException ex) { var h = HandleApiException(ex); if (h is not null) return h; }
        return Page();
    }
}
