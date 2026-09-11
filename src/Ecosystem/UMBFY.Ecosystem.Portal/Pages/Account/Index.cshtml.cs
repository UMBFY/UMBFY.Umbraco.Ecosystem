using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;

namespace UMBFY.Ecosystem.Portal.Pages.Account;

[Authorize]
public class IndexModel : PageModel
{
    private readonly IAccountClient _accounts;

    public IndexModel(IAccountClient accounts)
    {
        _accounts = accounts;
    }

    public PortalUserDto? UserProfile { get; private set; }

    public string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            UserProfile = await _accounts.MeAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }
        catch (PortalApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return RedirectToPage("/Account/Login");
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }
    }
}
