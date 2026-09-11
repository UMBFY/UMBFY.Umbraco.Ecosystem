using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Support;

public class DetailsModel : PortalPageModel
{
    private readonly ISupportClient _support;
    public DetailsModel(PortalSession session, IOrganizationClient organizations, ISupportClient support)
        : base(session, organizations) => _support = support;

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public PortalSupportDto? Submission { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        IActionResult? redirect = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (redirect is not null) return redirect;
        if (HasError) return Page();
        try
        {
            Submission = await _support.GetAsync(OrganizationId, Id, cancellationToken).ConfigureAwait(false);
            if (Submission is null) ErrorMessage = "Support request was not found or you do not have access.";
        }
        catch (PortalApiException ex) { var h = HandleApiException(ex); if (h is not null) return h; }
        return Page();
    }
}
