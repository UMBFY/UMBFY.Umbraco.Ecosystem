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

    public string? Email { get; set; }

    public string? StatusMessage { get; set; }

    public string? ErrorMessage { get; set; }

    [BindProperty]
    public ResendInput Resend { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(string? email, string? token, CancellationToken cancellationToken = default)
    {
        Email = email;
        if (!string.IsNullOrWhiteSpace(email))
        {
            Resend.Email = email;
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token))
        {
            return Page();
        }

        try
        {
            await _accounts.VerifyEmailAsync(email, token, cancellationToken).ConfigureAwait(false);
            StatusMessage = "Your email has been verified. You can now sign in.";
        }
        catch (PortalApiException)
        {
            ErrorMessage = "Verification failed. The link may be invalid or expired.";
        }

        return Page();
    }

    public async Task<IActionResult> OnPostResendAsync(CancellationToken cancellationToken = default)
    {
        Email = Resend.Email;
        try
        {
            await _accounts.ResendVerificationAsync(Resend.Email, cancellationToken).ConfigureAwait(false);
        }
        catch (PortalApiException)
        {
            // Generic response either way.
        }

        StatusMessage = "If an account exists and is not verified, a new verification email has been sent.";
        return Page();
    }

    public sealed class ResendInput
    {
        [Required]
        [EmailAddress]
        [StringLength(320)]
        public string Email { get; set; } = string.Empty;
    }
}
