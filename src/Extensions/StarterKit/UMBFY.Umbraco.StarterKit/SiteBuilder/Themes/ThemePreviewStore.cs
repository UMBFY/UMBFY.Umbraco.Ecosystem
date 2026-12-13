using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;

/// <summary>An unsaved design shown in the Theme Designer's live preview.</summary>
public sealed record ThemePreview(EffectiveTheme Theme, string Css, string? FontsHref, ThemeEngine.Designer.RecipeSections? Sections = null);

/// <summary>
/// Short-lived, unguessable preview tokens for the Theme Designer. A site page requested with
/// <c>?umbfyThemePreview=&lt;token&gt;</c> renders with the unsaved design (never cached, never indexed),
/// so editors see their real pages while they design. A token only changes the styling of that response.
/// </summary>
public sealed class ThemePreviewStore
{
    public const string QueryKey = "umbfyThemePreview";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    private readonly IMemoryCache _cache;

    public ThemePreviewStore(IMemoryCache cache) => _cache = cache;

    public string Create(ThemePreview preview)
    {
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        _cache.Set(Key(token), preview, Lifetime);
        return token;
    }

    /// <summary>Replaces the design behind an existing token (each change in the designer).</summary>
    public bool Update(string token, ThemePreview preview)
    {
        if (!IsWellFormed(token) || !_cache.TryGetValue(Key(token), out _))
        {
            return false;
        }

        _cache.Set(Key(token), preview, Lifetime);
        return true;
    }

    public ThemePreview? Find(string? token) =>
        IsWellFormed(token) && _cache.TryGetValue(Key(token!), out ThemePreview? preview) ? preview : null;

    private static string Key(string token) => "umbfy:theme-preview:" + token;

    private static bool IsWellFormed(string? token) =>
        token is { Length: 32 } && token.All(c => char.IsAsciiHexDigitLower(c) || char.IsAsciiDigit(c));
}
