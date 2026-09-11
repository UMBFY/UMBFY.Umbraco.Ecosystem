using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;

namespace UMBFY.Ecosystem.Portal.Pages.Account;

[AllowAnonymous]
public class ResetPasswordModel : PageModel
{
    private readonly IAccountClient _accounts;

    public ResetPasswordModel(IAccountClient accounts)
    {
        _accounts = accounts;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? StatusMessage { get; set; }

    public string? ErrorMessage { get; set; }

    public IActionResult OnGet(string? email = null, string? token = null)
    {
        Input.Email = email ?? string.Empty;
        Input.Token = token ?? string.Empty;
        if (string.IsNullOrWhiteSpace(Input.Email) || string.IsNullOrWhiteSpace(Input.Token))
        {
            ErrorMessage = "This reset link is incomplete. Request a new password reset email.";
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            await _accounts
                .ResetPasswordAsync(Input.Email, Input.Token, Input.NewPassword, cancellationToken)
                .ConfigureAwait(false);
            StatusMessage = "Password updated. You can sign in with your new password.";
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return Page();
    }

    public sealed class InputModel
    {
        [Required]
        [EmailAddress]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Token { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [StringLength(128, MinimumLength = 12)]
        [Display(Name = "New password")]
        public string NewPassword { get; set; } = string.Empty;
    }
}
