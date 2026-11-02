using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using UMBFY.Ecosystem.Portal.Models;

namespace UMBFY.Ecosystem.Portal.Security;

public static class PortalSignIn
{
    /// <summary>
    /// Portal browser session is a secure HttpOnly cookie that holds the API access token,
    /// refresh token, and session id server-side in the auth ticket. Tokens are never exposed to JS.
    /// </summary>
    public static async Task SignInAsync(HttpContext httpContext, AuthResponseDto auth, PortalSession session)
    {
        List<Claim> claims =
        [
            new(ClaimTypes.NameIdentifier, auth.UserId.ToString("D")),
            new(ClaimTypes.Email, auth.Email),
            new(ClaimTypes.Name, auth.DisplayName),
            new(PortalClaimTypes.DisplayName, auth.DisplayName),
            new(PortalClaimTypes.AccessToken, auth.AccessToken),
            new(PortalClaimTypes.RefreshToken, auth.RefreshToken),
            new(PortalClaimTypes.SessionId, auth.SessionId.ToString("D")),
            new(PortalClaimTypes.AccessTokenExpires, auth.ExpiresUtc.ToString("O")),
            new(PortalClaimTypes.ActiveOrganizationId, auth.DefaultOrganizationId.ToString("D")),
        ];

        ClaimsIdentity identity = new(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        ClaimsPrincipal principal = new(identity);

        // Cookie outlives short-lived access tokens; refresh keeps API access alive.
        DateTimeOffset cookieExpiry = DateTimeOffset.UtcNow.AddDays(14);
        AuthenticationProperties properties = new()
        {
            IsPersistent = true,
            ExpiresUtc = cookieExpiry,
            AllowRefresh = true,
        };

        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            properties).ConfigureAwait(false);

        session.SetActiveOrganization(auth.DefaultOrganizationId);
    }
}
