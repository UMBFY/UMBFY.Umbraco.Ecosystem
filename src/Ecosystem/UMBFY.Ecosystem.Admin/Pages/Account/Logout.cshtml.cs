using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Admin.Security;

namespace UMBFY.Ecosystem.Admin.Pages.Account;

public class LogoutModel : PageModel
{
    private readonly IAdminApiClient _api;
    private readonly AdminSession _session;

    public LogoutModel(IAdminApiClient api, AdminSession session)
    {
        _api = api;
        _session = session;
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _api.LogoutAsync(_session.SessionId, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // best effort
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        return RedirectToPage("/Account/Login");
    }
}
