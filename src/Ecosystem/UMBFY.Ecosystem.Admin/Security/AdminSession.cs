using System.Security.Claims;

namespace UMBFY.Ecosystem.Admin.Security;

public static class AdminClaimTypes
{
    public const string AccessToken = "umbfy_admin_access_token";
    public const string RefreshToken = "umbfy_admin_refresh_token";
    public const string SessionId = "umbfy_admin_session_id";
    public const string AccessTokenExpires = "umbfy_admin_access_exp";
    public const string DisplayName = "umbfy_admin_display_name";
    public const string Role = "umbfy_admin_role";
}

public sealed class AdminSession
{
    public const string SessionHeader = "X-UMBFY-Admin-Session-Id";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public AdminSession(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public bool IsAuthenticated =>
        _httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public Guid? OperatorId
    {
        get
        {
            string? value = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(value, out Guid id) ? id : null;
        }
    }

    public string? Email => _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.Email);

    public string? DisplayName =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(AdminClaimTypes.DisplayName)
        ?? _httpContextAccessor.HttpContext?.User.Identity?.Name;

    public string? Role => _httpContextAccessor.HttpContext?.User.FindFirstValue(AdminClaimTypes.Role);

    public string? AccessToken =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(AdminClaimTypes.AccessToken);

    public string? RefreshToken =>
        _httpContextAccessor.HttpContext?.User.FindFirstValue(AdminClaimTypes.RefreshToken);

    public Guid? SessionId
    {
        get
        {
            string? value = _httpContextAccessor.HttpContext?.User.FindFirstValue(AdminClaimTypes.SessionId);
            return Guid.TryParse(value, out Guid id) ? id : null;
        }
    }

    public DateTimeOffset? AccessTokenExpiresUtc
    {
        get
        {
            string? value = _httpContextAccessor.HttpContext?.User.FindFirstValue(AdminClaimTypes.AccessTokenExpires);
            return DateTimeOffset.TryParse(value, out DateTimeOffset exp) ? exp : null;
        }
    }

    public bool IsAtLeast(string roleName)
    {
        if (string.IsNullOrWhiteSpace(Role) || string.IsNullOrWhiteSpace(roleName))
        {
            return false;
        }

        string[] order = ["ReadOnly", "Support", "Finance", "ReleaseManager", "Operations", "SuperAdmin"];
        int current = Array.FindIndex(order, x => string.Equals(x, Role, StringComparison.OrdinalIgnoreCase));
        int required = Array.FindIndex(order, x => string.Equals(x, roleName, StringComparison.OrdinalIgnoreCase));
        return current >= 0 && required >= 0 && current >= required;
    }

    public bool CanMutateSupport => IsAtLeast("Support");

    public bool CanMutateFinance =>
        string.Equals(Role, "Finance", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Role, "Operations", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase);

    public bool CanMutateLicenses => IsAtLeast("Operations");

    public bool CanMutateReleases =>
        string.Equals(Role, "ReleaseManager", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase);

    public bool CanRetryOperations => IsAtLeast("Operations");
}
