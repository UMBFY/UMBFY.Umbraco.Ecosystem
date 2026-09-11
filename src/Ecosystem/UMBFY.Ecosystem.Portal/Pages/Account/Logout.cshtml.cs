using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Account;

[Authorize]
[ValidateAntiForgeryToken]
public class LogoutModel : PageModel
{
    private readonly IAccountClient _accounts;
    private readonly PortalSession _session;

    public LogoutModel(IAccountClient accounts, PortalSession session)
    {
        _accounts = accounts;
        _session = session;
    }

    public IActionResult OnGet() => RedirectToPage("/Dashboard/Index");

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        Guid? sessionId = _session.SessionId;
        try
        {
            if (sessionId is not null)
            {
                await _accounts.LogoutAsync(sessionId, cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            // Always clear local cookie even if API logout fails.
        }

        _session.ClearActiveOrganization();
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        return RedirectToPage("/Account/Login");
    }
}
