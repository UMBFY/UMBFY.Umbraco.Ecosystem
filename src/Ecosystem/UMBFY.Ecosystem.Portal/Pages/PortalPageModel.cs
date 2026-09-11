using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages;

[Authorize]
public abstract class PortalPageModel : PageModel
{
    protected PortalPageModel(PortalSession session, IOrganizationClient organizations)
    {
        Session = session;
        Organizations = organizations;
    }

    protected PortalSession Session { get; }

    protected IOrganizationClient Organizations { get; }

    public string? ErrorMessage { get; protected set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public Guid OrganizationId { get; protected set; }

    public IReadOnlyList<PortalOrganizationDto> AvailableOrganizations { get; protected set; } = [];

    protected async Task<IActionResult?> EnsureOrganizationAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            AvailableOrganizations = await Organizations.ListAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (PortalApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return RedirectToPage("/Account/Login");
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
            return null;
        }

        Guid? active = Session.ActiveOrganizationId;
        if (active is Guid current
            && AvailableOrganizations.Any(o => o.Id == current))
        {
            OrganizationId = current;
            return null;
        }

        PortalOrganizationDto? first = AvailableOrganizations.FirstOrDefault();
        if (first is null)
        {
            ErrorMessage = "No organization is available for your account.";
            return null;
        }

        Session.SetActiveOrganization(first.Id);
        OrganizationId = first.Id;
        return null;
    }

    protected IActionResult? HandleApiException(PortalApiException ex)
    {
        if (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return RedirectToPage("/Account/Login");
        }

        ErrorMessage = ex.Message;
        return null;
    }
}
