using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Admin.Security;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Account;

[AllowAnonymous]
public class LoginModel : PageModel
{
    private readonly IAdminApiClient _api;
    private readonly IWebHostEnvironment _environment;

    public LoginModel(IAdminApiClient api, IWebHostEnvironment environment)
    {
        _api = api;
        _environment = environment;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ErrorMessage { get; set; }

    public string? ReturnUrl { get; set; }

    public bool ShowDemoCredentials => _environment.IsDevelopment();

    public IActionResult OnGet(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToPage("/Dashboard/Index");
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
            AdminAuthResponseDto? auth = await _api
                .LoginAsync(Input.Email, Input.Password, cancellationToken)
                .ConfigureAwait(false);
            if (auth is null)
            {
                ErrorMessage = "Invalid email or password.";
                return Page();
            }

            await AdminSignIn.SignInAsync(HttpContext, auth).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToPage("/Dashboard/Index");
        }
        catch (AdminApiException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized)
        {
            ErrorMessage = "Invalid email or password.";
            return Page();
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }
    }

    public sealed class InputModel
    {
        [Required]
        [EmailAddress]
        [StringLength(320)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [StringLength(128)]
        public string Password { get; set; } = string.Empty;
    }
}
