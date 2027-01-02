using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Account;

[AllowAnonymous]
public class LoginModel : PageModel
{
    private readonly IAccountClient _accounts;
    private readonly PortalSession _session;

    public LoginModel(IAccountClient accounts, PortalSession session)
    {
        _accounts = accounts;
        _session = session;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ErrorMessage { get; set; }

    public string? ErrorCode { get; set; }

    public string? ReturnUrl { get; set; }

    public IActionResult OnGet(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return SignUpIntent.IsSafeLocalPath(returnUrl)
                ? LocalRedirect(returnUrl!)
                : RedirectToPage("/Dashboard/Index");
        }

        ReturnUrl = returnUrl;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        ReturnUrl = returnUrl;
        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            AuthResponseDto? auth = await _accounts
                .LoginAsync(Input.Email, Input.Password, cancellationToken)
                .ConfigureAwait(false);

            if (auth is null)
            {
                ErrorMessage = "Invalid email or password.";
                return Page();
            }

            await PortalSignIn.SignInAsync(HttpContext, auth, _session).ConfigureAwait(false);

            // A plan chosen on the pricing page before signing up wins only when the sign-in names no destination.
            string? intent = SignUpIntent.Take(HttpContext);
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            if (intent is not null)
            {
                return LocalRedirect(intent);
            }

            return RedirectToPage("/Dashboard/Index");
        }
        catch (PortalApiException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized)
        {
            ErrorMessage = "Invalid email or password.";
            return Page();
        }
        catch (PortalApiException ex) when (ex.StatusCode is HttpStatusCode.Forbidden)
        {
            ErrorMessage = ex.Message;
            ErrorCode = ex.Code;
            return Page();
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
            ErrorCode = ex.Code;
            return Page();
        }
    }

    public sealed class InputModel
    {
        [Required]
        [EmailAddress]
        [StringLength(320)]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [StringLength(128)]
        [Display(Name = "Password")]
        public string Password { get; set; } = string.Empty;
    }
}
