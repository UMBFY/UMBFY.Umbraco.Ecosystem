using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;

namespace UMBFY.Ecosystem.Portal.Pages.Account;

[AllowAnonymous]
public class RegisterModel : PageModel
{
    private readonly IAccountClient _accounts;

    public RegisterModel(IAccountClient accounts)
    {
        _accounts = accounts;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ErrorMessage { get; set; }

    /// <summary>Where to go after the account is verified and signed in, e.g. the plan chosen on the pricing page.</summary>
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return SignUpIntent.IsSafeLocalPath(ReturnUrl)
                ? LocalRedirect(ReturnUrl!)
                : RedirectToPage("/Dashboard/Index");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            var result = await _accounts
                .RegisterAsync(
                    Input.Email,
                    Input.DisplayName,
                    Input.Password,
                    Input.OrganizationName,
                    cancellationToken)
                .ConfigureAwait(false);

            if (result is null)
            {
                ErrorMessage = "Registration failed. Please try again.";
                return Page();
            }

            SignUpIntent.Remember(HttpContext, ReturnUrl);
            return RedirectToPage("/Account/VerifyEmail", new { email = result.Email, registered = true });
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }
    }

    public sealed class InputModel
    {
        [Required]
        [Display(Name = "Display name")]
        [StringLength(120, MinimumLength = 2)]
        public string DisplayName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(320)]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [StringLength(128, MinimumLength = 12)]
        [Display(Name = "Password")]
        public string Password { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Organization name")]
        [StringLength(160, MinimumLength = 2)]
        public string OrganizationName { get; set; } = string.Empty;
    }
}
