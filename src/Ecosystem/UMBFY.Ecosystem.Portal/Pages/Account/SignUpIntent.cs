namespace UMBFY.Ecosystem.Portal.Pages.Account;

/// <summary>
/// Remembers where a visitor was heading (a plan on the pricing page) while they create an account and verify their
/// email, which usually happens through a link in a new tab. Holds a local path only, never an absolute URL.
/// </summary>
public static class SignUpIntent
{
    public const string CookieName = "umbfy.signup-intent";
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);

    /// <summary>True for an app-relative path such as <c>/products/…</c>; false for anything that could leave the site.</summary>
    public static bool IsSafeLocalPath(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && path.Length <= 512
        && path[0] == '/'
        && (path.Length == 1 || (path[1] != '/' && path[1] != '\\'))
        && !path.Contains("://", StringComparison.Ordinal)
        && !path.Any(char.IsControl);

    public static void Remember(HttpContext context, string? path)
    {
        if (!IsSafeLocalPath(path))
        {
            return;
        }

        context.Response.Cookies.Append(CookieName, path!, new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            MaxAge = Lifetime,
            Path = "/",
        });
    }

    /// <summary>Returns the remembered path once and forgets it.</summary>
    public static string? Take(HttpContext context)
    {
        if (!context.Request.Cookies.TryGetValue(CookieName, out string? path))
        {
            return null;
        }

        context.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" });
        return IsSafeLocalPath(path) ? path : null;
    }
}
