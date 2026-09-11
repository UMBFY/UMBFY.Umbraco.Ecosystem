using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using UMBFY.Ecosystem.Portal.Models;

namespace UMBFY.Ecosystem.Portal.Security;

public static class PortalSignIn
{
    public static async Task SignInAsync(HttpContext httpContext, AuthResponseDto auth, PortalSession session)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, auth.UserId.ToString("D")),
            new(ClaimTypes.Email, auth.Email),
            new(ClaimTypes.Name, auth.DisplayName),
            new(PortalClaimTypes.DisplayName, auth.DisplayName),
            new(PortalClaimTypes.AccessToken, auth.AccessToken),
            new(PortalClaimTypes.ActiveOrganizationId, auth.DefaultOrganizationId.ToString("D")),
        ];

        ClaimsIdentity identity = new(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        ClaimsPrincipal principal = new(identity);
        AuthenticationProperties properties = new()
        {
            IsPersistent = true,
            ExpiresUtc = auth.ExpiresUtc,
            AllowRefresh = true,
        };

        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            properties).ConfigureAwait(false);

        session.SetActiveOrganization(auth.DefaultOrganizationId);
    }
}
