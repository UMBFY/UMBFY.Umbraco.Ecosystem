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
        };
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
