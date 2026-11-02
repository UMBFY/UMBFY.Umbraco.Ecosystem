using System.Security.Claims;

namespace UMBFY.Ecosystem.Portal.Security;

public static class PortalClaimTypes
{
    public const string AccessToken = "umbfy_access_token";
    public const string RefreshToken = "umbfy_refresh_token";
    public const string SessionId = "umbfy_session_id";
    public const string AccessTokenExpires = "umbfy_access_exp";
    public const string ActiveOrganizationId = "umbfy_org_id";
    public const string DisplayName = "umbfy_display_name";
}

public sealed class PortalSession
{
    public const string OrganizationCookie = "umbfy.portal.org";
    public const string OrganizationHeader = "X-UMBFY-Organization-Id";
    public const string SessionHeader = "X-UMBFY-Session-Id";

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IWebHostEnvironment _environment;

    public PortalSession(IHttpContextAccessor httpContextAccessor, IWebHostEnvironment environment)
    {
        _httpContextAccessor = httpContextAccessor;
        _environment = environment;
    }

    public bool IsAuthenticated =>
        _httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public Guid? UserId
    {
        get
        {
            string? value = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out Guid id) ? id : null;
        }
    }

    public string? Email => _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Email);

    public string? DisplayName =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(PortalClaimTypes.DisplayName)
        ?? _httpContextAccessor.HttpContext?.User.Identity?.Name;

    public string? AccessToken =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(PortalClaimTypes.AccessToken);

    public string? RefreshToken =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(PortalClaimTypes.RefreshToken);

    public Guid? SessionId
    {
        get
        {
            string? value = _httpContextAccessor.HttpContext?.User.FindFirstValue(PortalClaimTypes.SessionId);
            return Guid.TryParse(value, out Guid id) ? id : null;
        }
    }

    public DateTimeOffset? AccessTokenExpiresUtc
    {
        get
        {
            string? value = _httpContextAccessor.HttpContext?.User.FindFirstValue(PortalClaimTypes.AccessTokenExpires);
            return DateTimeOffset.TryParse(value, out DateTimeOffset exp) ? exp : null;
        }
    }

    public Guid? ActiveOrganizationId
    {
        get
        {
            HttpContext? http = _httpContextAccessor.HttpContext;
            if (http is null)
            {
                return null;
            }

            // Preference only — API membership checks are authoritative.
            if (http.Request.Cookies.TryGetValue(OrganizationCookie, out string? cookie)
                && Guid.TryParse(cookie, out Guid fromCookie))
            {
                return fromCookie;
            }

            string? claim = http.User.FindFirstValue(PortalClaimTypes.ActiveOrganizationId);
            return Guid.TryParse(claim, out Guid fromClaim) ? fromClaim : null;
        }
    }

    public void SetActiveOrganization(Guid organizationId)
    {
        HttpContext http = _httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException("No active HTTP context.");
        http.Response.Cookies.Append(
            OrganizationCookie,
            organizationId.ToString("D"),
            CreateCookieOptions(http, DateTimeOffset.UtcNow.AddDays(30)));
    }

    public void ClearActiveOrganization() =>
        _httpContextAccessor.HttpContext?.Response.Cookies.Delete(OrganizationCookie);

    public CookieOptions CreateCookieOptions(HttpContext http, DateTimeOffset expires)
    {
        bool preferSecure = !_environment.IsDevelopment()
            || string.Equals(
                http.Request.Headers["X-Forwarded-Proto"],
                "https",
                StringComparison.OrdinalIgnoreCase)
            || http.Request.IsHttps;

        return new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = preferSecure,
            Path = "/",
            Expires = expires,
        };
    }
}
