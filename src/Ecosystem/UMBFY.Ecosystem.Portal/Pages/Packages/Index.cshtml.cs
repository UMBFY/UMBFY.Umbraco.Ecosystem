using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Packages;

public class IndexModel : PortalPageModel
{
    private readonly IPackageClient _packages;
    public IndexModel(PortalSession session, IOrganizationClient organizations, IPackageClient packages)
        : base(session, organizations) => _packages = packages;

    public IReadOnlyList<PortalPackageDto> Packages { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null) return redirect;
        if (HasError) return Page();
        try { Packages = await _packages.ListAsync(OrganizationId, cancellationToken).ConfigureAwait(false); }
        catch (PortalApiException ex) { var h = HandleApiException(ex); if (h is not null) return h; }
        return Page();
    }
}
