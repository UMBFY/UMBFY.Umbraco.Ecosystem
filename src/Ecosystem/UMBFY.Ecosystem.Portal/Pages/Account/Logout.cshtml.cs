using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Account;

[Authorize]
public class LogoutModel : PageModel
{
    private readonly IAccountClient _accounts;
    private readonly PortalSession _session;

    public LogoutModel(IAccountClient accounts, PortalSession session)
    {
        _accounts = accounts;
        _session = session;
    }

    public IActionResult OnGet()
    {
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _accounts.LogoutAsync(_session.SessionId, cancellationToken).ConfigureAwait(false);
        }
        catch (PortalApiException)
        {
            // Best-effort server logout; always clear local session.
        }

        _session.ClearActiveOrganization();
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        return RedirectToPage("/Account/Login");
    }
}
