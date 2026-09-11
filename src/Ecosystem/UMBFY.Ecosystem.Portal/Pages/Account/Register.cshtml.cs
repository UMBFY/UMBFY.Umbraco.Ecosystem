using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Account;

[AllowAnonymous]
public class RegisterModel : PageModel
{
    private readonly IAccountClient _accounts;
    private readonly PortalSession _session;

    public RegisterModel(IAccountClient accounts, PortalSession session)
    {
        _accounts = accounts;
        _session = session;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ErrorMessage { get; set; }

    public IActionResult OnGet()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToPage("/Dashboard/Index");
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
            AuthResponseDto? auth = await _accounts
                .RegisterAsync(
                    Input.Email,
                    Input.DisplayName,
                    Input.Password,
                    string.IsNullOrWhiteSpace(Input.OrganizationName) ? null : Input.OrganizationName,
                    cancellationToken)
                .ConfigureAwait(false);

            if (auth is null)
            {
                ErrorMessage = "Registration failed. Please try again.";
                return Page();
            }

            await PortalSignIn.SignInAsync(HttpContext, auth, _session).ConfigureAwait(false);
            return RedirectToPage("/Dashboard/Index");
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
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [StringLength(128, MinimumLength = 8)]
        [Display(Name = "Password")]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Organization name (optional)")]
        [StringLength(160)]
        public string? OrganizationName { get; set; }
    }
}
