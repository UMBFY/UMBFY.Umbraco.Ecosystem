using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Security;

public static class AdminSignIn
{
    public static async Task SignInAsync(HttpContext httpContext, AdminAuthResponseDto auth)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, auth.OperatorId.ToString("D")),
            new(ClaimTypes.Email, auth.Email),
            new(ClaimTypes.Name, auth.DisplayName),
            new(AdminClaimTypes.DisplayName, auth.DisplayName),
            new(AdminClaimTypes.Role, auth.Role),
            new(AdminClaimTypes.AccessToken, auth.AccessToken),
            new(AdminClaimTypes.RefreshToken, auth.RefreshToken),
            new(AdminClaimTypes.SessionId, auth.SessionId.ToString("D")),
            new(AdminClaimTypes.AccessTokenExpires, auth.AccessTokenExpiresUtc.ToString("O")),
        ];

        ClaimsIdentity identity = new(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        ClaimsPrincipal principal = new(identity);

        AuthenticationProperties properties = new()
        {
            IsPersistent = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddDays(1),
            AllowRefresh = true,
        };

        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            properties).ConfigureAwait(false);
    }
}
