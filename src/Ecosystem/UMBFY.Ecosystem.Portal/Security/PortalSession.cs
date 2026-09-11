using System.Security.Claims;

namespace UMBFY.Ecosystem.Portal.Security;

public static class PortalClaimTypes
{
    public const string AccessToken = "umbfy_access_token";
    public const string ActiveOrganizationId = "umbfy_org_id";
    public const string DisplayName = "umbfy_display_name";
}

public sealed class PortalSession
{
    public const string OrganizationCookie = "umbfy.portal.org";
    public const string OrganizationHeader = "X-UMBFY-Organization-Id";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public PortalSession(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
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

    public Guid? ActiveOrganizationId
    {
        get
        {
            HttpContext? http = _httpContextAccessor.HttpContext;
            if (http is null)
            {
                return null;
            }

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
            new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Secure = http.Request.IsHttps,
                Expires = DateTimeOffset.UtcNow.AddDays(30),
            });
    }

    public void ClearActiveOrganization() =>
        _httpContextAccessor.HttpContext?.Response.Cookies.Delete(OrganizationCookie);
}
