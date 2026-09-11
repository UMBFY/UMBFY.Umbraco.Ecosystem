using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Support;

public class IndexModel : PortalPageModel
{
    private readonly ISupportClient _support;
    public IndexModel(PortalSession session, IOrganizationClient organizations, ISupportClient support)
        : base(session, organizations) => _support = support;

    public IReadOnlyList<PortalSupportDto> Submissions { get; private set; } = [];

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null) return redirect;
        if (HasError) return Page();
        try { Submissions = await _support.ListAsync(OrganizationId, cancellationToken).ConfigureAwait(false); }
        catch (PortalApiException ex) { var h = HandleApiException(ex); if (h is not null) return h; }
        return Page();
    }
}
