using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;

namespace UMBFY.Ecosystem.Portal.Pages.Account;

[AllowAnonymous]
public class VerifyEmailModel : PageModel
{
    private readonly IAccountClient _accounts;

    public VerifyEmailModel(IAccountClient accounts)
    {
        _accounts = accounts;
    }

    [BindProperty(SupportsGet = true)]
    [EmailAddress]
    public string? Email { get; set; }

    public bool Registered { get; private set; }

    public bool Verified { get; private set; }

    public string? StatusMessage { get; private set; }

    public string? ErrorMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync(
        string? email = null,
        string? token = null,
        bool registered = false,
        CancellationToken cancellationToken = default)
    {
        Registered = registered;
        if (!string.IsNullOrWhiteSpace(email))
        {
            Email = email;
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
        {
            if (registered)
            {
                StatusMessage = "Account created. Check your inbox for a verification email.";
            }

            return Page();
        }

        try
        {
            await _accounts.VerifyEmailAsync(email, token, cancellationToken).ConfigureAwait(false);
            Verified = true;
            StatusMessage = "Email verified. You can sign in now.";
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostResendAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(Email) || !new EmailAddressAttribute().IsValid(Email))
        {
            ErrorMessage = "Enter a valid email address.";
            return Page();
        }

        try
        {
            await _accounts.ResendVerificationAsync(Email, cancellationToken).ConfigureAwait(false);
            StatusMessage = "If an account needs verification, a new email was sent.";
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return Page();
    }
}
