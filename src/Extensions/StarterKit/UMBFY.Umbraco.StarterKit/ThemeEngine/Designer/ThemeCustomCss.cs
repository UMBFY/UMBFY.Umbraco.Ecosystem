using System.Text;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>Sanitises Theme Designer Custom CSS (Phase D) before it is appended to compiled ExtraCss.</summary>
public static partial class ThemeCustomCss
{
    public const int MaxLength = 8_000;

    /// <summary>Returns safe CSS or null when empty / rejected.</summary>
    public static string? Sanitize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        string css = raw.Replace("\0", string.Empty, StringComparison.Ordinal).Trim();
        if (css.Length > MaxLength)
        {
            css = css[..MaxLength];
        }

        if (Dangerous().IsMatch(css))
        {
            return null;
        }

        // "<" never appears in valid CSS outside strings; dropping it keeps the inline-<style> fallback safe.
        // ">" is the child combinator and must survive.
        css = Htmlish().Replace(css, string.Empty);
        return string.IsNullOrWhiteSpace(css) ? null : css;
    }

    /// <summary>
    /// Appends custom CSS for a theme. Declaration-only snippets are scoped to the theme attribute; full rules are
    /// kept as written, which is safe because the theme file only loads on pages that use this theme. Remote and
    /// scheme URLs (<c>url(https://…)</c>, <c>url(//…)</c>) are rejected: they could leak page data to a third party.
    /// </summary>
    public static void Append(StringBuilder css, string themeId, string? customCss)
    {
        string? safe = Sanitize(customCss);
        if (safe is null)
        {
            return;
        }

        css.Append("/* umbfy theme custom css */\n");
        if (safe.Contains('{', StringComparison.Ordinal))
        {
            css.Append(safe);
            if (!safe.EndsWith('\n'))
            {
                css.Append('\n');
            }

            return;
        }

        css.Append("[data-umbfy-theme=\"").Append(themeId).Append("\"]{").Append(safe);
        if (!safe.EndsWith(';'))
        {
            css.Append(';');
        }

        css.Append("}\n");
    }

    [GeneratedRegex(
        @"</?\s*script|</?\s*style|@import\b|javascript:|expression\s*\(|behavior\s*:|url\s*\(\s*['""]?\s*(data:|[a-z][a-z0-9+.\-]*:|//)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Dangerous();

    [GeneratedRegex(@"<", RegexOptions.CultureInvariant)]
    private static partial Regex Htmlish();
}
