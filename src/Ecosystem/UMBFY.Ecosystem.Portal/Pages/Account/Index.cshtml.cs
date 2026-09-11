using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Account;

[Authorize]
public class IndexModel : PageModel
{
    private readonly IAccountClient _accounts;
    private readonly PortalSession _session;

    public IndexModel(IAccountClient accounts, PortalSession session)
    {
        _accounts = accounts;
        _session = session;
    }

    public PortalUserDto? UserProfile { get; private set; }

    public IReadOnlyList<PortalAuthSessionDto> Sessions { get; private set; } = [];

    public string? StatusMessage { get; set; }

    public string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    [BindProperty]
    public ChangePasswordInput ChangePassword { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        return await LoadPageAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostChangePasswordAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await LoadPageAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        try
        {
            await _accounts
                .ChangePasswordAsync(ChangePassword.CurrentPassword, ChangePassword.NewPassword, cancellationToken)
                .ConfigureAwait(false);

            _session.ClearActiveOrganization();
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
            return RedirectToPage("/Account/Login");
        }
        catch (PortalApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return RedirectToPage("/Account/Login");
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
            await LoadPageAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }
    }

    public async Task<IActionResult> OnPostRevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        try
        {
            await _accounts.RevokeSessionAsync(sessionId, cancellationToken).ConfigureAwait(false);
            if (_session.SessionId == sessionId)
            {
                _session.ClearActiveOrganization();
                await HttpContext
                    .SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme)
                    .ConfigureAwait(false);
                return RedirectToPage("/Account/Login");
            }

            StatusMessage = "Session revoked.";
        }
        catch (PortalApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return RedirectToPage("/Account/Login");
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadPageAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostRevokeOthersAsync(CancellationToken cancellationToken)
    {
        Guid? currentSessionId = _session.SessionId;
        if (currentSessionId is null)
        {
            return RedirectToPage("/Account/Login");
        }

        try
        {
            await _accounts.RevokeOtherSessionsAsync(currentSessionId.Value, cancellationToken).ConfigureAwait(false);
            StatusMessage = "Other sessions revoked.";
        }
        catch (PortalApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return RedirectToPage("/Account/Login");
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadPageAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    private async Task<IActionResult> LoadPageAsync(CancellationToken cancellationToken)
    {
        try
        {
            UserProfile = await _accounts.MeAsync(cancellationToken).ConfigureAwait(false);
            Sessions = await _accounts.ListSessionsAsync(cancellationToken).ConfigureAwait(false);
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

    public sealed class ChangePasswordInput
    {
        [Required]
        [DataType(DataType.Password)]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [StringLength(128, MinimumLength = 12)]
        public string NewPassword { get; set; } = string.Empty;
    }
}
