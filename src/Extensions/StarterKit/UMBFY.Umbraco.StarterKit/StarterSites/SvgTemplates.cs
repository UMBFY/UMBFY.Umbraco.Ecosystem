using System.Security;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.StarterSites;

/// <summary>
/// Fills SVG templates with the chosen theme's colours and the site name, so the generated
/// illustrations, logo and avatars match the site from the first page view.
/// </summary>
public static partial class SvgTemplates
{
    public static IReadOnlyDictionary<string, string> ThemeVariables(ThemeDefinition theme, string siteName) =>
        ThemeVariables(theme.Configuration.Tokens.Colors, siteName);

    /// <summary>
    /// The same variables from a resolved palette, for a website on a theme an editor built: its colours live in
    /// the compiled tokens, not in a built-in theme definition.
    /// </summary>
    public static IReadOnlyDictionary<string, string> ThemeVariables(ColorPalette colors, string siteName)
    {
        ArgumentNullException.ThrowIfNull(colors);
        BrandColorTokens brand = colors.ResolvedBrand;
        SurfaceColorTokens surfaces = colors.ResolvedSurfaces;
        TextColorTokens text = colors.ResolvedText;
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["primary"] = brand.Primary,
            ["primaryHover"] = brand.PrimaryHover,
            ["secondary"] = brand.Secondary,
            ["accent"] = brand.Accent,
            ["page"] = surfaces.Page,
            ["surface"] = surfaces.Primary,
            ["surface2"] = surfaces.Secondary,
            ["muted"] = surfaces.Muted,
            ["inverse"] = surfaces.Inverse,
            ["text"] = text.Primary,
            ["textMuted"] = text.Muted,
            ["onPrimary"] = colors.ResolvedButtons.PrimaryForeground,
            ["siteName"] = siteName,
            ["initials"] = Initials(siteName),
            ["logoWidth"] = LogoWidth(siteName).ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
    }

    /// <summary>
    /// 0.105: the width of the logo templates (a 44px mark, a 12px gap, then the name in 22px bold), so a long site
    /// name is not clipped by a fixed 260px canvas ("Photo check agenc"). The name's width is estimated per letter
    /// for a bold system sans; it errs wide, which only adds a little transparent space after the name.
    /// </summary>
    public static int LogoWidth(string siteName)
    {
        const double fontSize = 22;
        double em = 0;
        foreach (char c in siteName ?? string.Empty)
        {
            em += c switch
            {
                'i' or 'j' or 'l' or '.' or ',' or '\'' or '|' or '!' or ':' or ';' or 'I' => 0.3,
                'f' or 't' or 'r' or ' ' or '-' or '(' or ')' => 0.38,
                'm' or 'w' => 0.9,
                'M' or 'W' => 1.0,
                _ when char.IsUpper(c) || char.IsDigit(c) => 0.72,
                _ => 0.62,
            };
        }

        return Math.Max(120, (int)Math.Ceiling(56 + em * fontSize + 8));
    }

    /// <summary>Replaces <c>{{name}}</c> placeholders (values are XML-escaped). Unknown placeholders become empty.</summary>
    public static string Render(string template, IReadOnlyDictionary<string, string> variables, IReadOnlyDictionary<string, string>? overrides = null) =>
        Placeholder().Replace(template, match =>
        {
            string key = match.Groups[1].Value;
            string? value = overrides is not null && overrides.TryGetValue(key, out string? custom)
                ? custom
                : variables.GetValueOrDefault(key);
            return SecurityElement.Escape(value ?? string.Empty);
        });

    public static string Initials(string name)
    {
        string[] words = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return words.Length switch
        {
            0 => "?",
            1 => words[0][..Math.Min(2, words[0].Length)].ToUpperInvariant(),
            _ => string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[^1][0])),
        };
    }

    [GeneratedRegex(@"\{\{([A-Za-z0-9]+)\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();
}
