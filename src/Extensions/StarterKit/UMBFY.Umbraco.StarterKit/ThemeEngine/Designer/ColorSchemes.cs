using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>One readability check of a colour scheme (WCAG 2.x contrast ratio).</summary>
/// <param name="Pair">text, muted, link or border.</param>
/// <param name="Ratio">The measured contrast ratio.</param>
/// <param name="Required">4.5 for text, 3 for borders (a UI boundary).</param>
/// <param name="Blocking">Whether a failure must stop the theme being published.</param>
public sealed record SchemeContrastCheck(string Pair, double Ratio, double Required, bool Blocking)
{
    public bool Passes => Ratio >= Required;
}

/// <summary>
/// A colour scheme ready to render: a background and the colours that read well on it. Text, muted text and
/// links are always raised to WCAG AA (4.5:1); the border is decorative and only checked against 3:1.
/// </summary>
public sealed record ResolvedColorScheme(
    string Id,
    string Name,
    bool BuiltIn,
    string Background,
    string Foreground,
    string Muted,
    string Link,
    string Border,
    string Hover,
    IReadOnlyList<SchemeContrastCheck> Checks)
{
    public bool IsDark => ColorMath.IsDark(Background);
}

/// <summary>
/// SK-08.12 colour schemes: a background plus the foreground, muted, link and border colours that belong to it.
/// Every theme gets the built-in schemes derived from its palette; a Theme Designer recipe can add custom ones.
/// Components pick a scheme (<c>.umbfy-scheme--{id}</c>) instead of a raw colour, so the text colours follow
/// automatically and a theme change restyles every block that inherits.
/// </summary>
public static partial class ColorSchemes
{
    /// <summary>Most custom schemes a theme may define.</summary>
    public const int MaxCustom = 8;

    /// <summary>Built-in scheme ids, in the order the pickers show them.</summary>
    public static IReadOnlyList<(string Id, string Name)> BuiltIn { get; } =
    [
        ("page", "Page"),
        ("surface", "Surface"),
        ("soft", "Soft"),
        ("muted", "Muted"),
        ("light", "Light"),
        ("brand", "Brand"),
        ("brand-secondary", "Brand secondary"),
        ("accent", "Accent"),
        ("dark", "Dark"),
        ("success", "Success"),
        ("warning", "Warning"),
        ("error", "Error"),
    ];

    public static bool IsBuiltIn(string? id) => id is not null && BuiltIn.Any(b => b.Id == id);

    /// <summary>A safe scheme id: lowercase letters, digits and hyphens, 2–32 characters.</summary>
    public static bool IsValidId(string? id) => id is not null && IdPattern().IsMatch(id);

    /// <summary>
    /// The built-in schemes of a resolved token set (token id → value), then the custom ones. A scheme whose
    /// background is not a plain colour (for example a token that resolves to a gradient) is left out.
    /// </summary>
    public static IReadOnlyList<ResolvedColorScheme> Resolve(
        IReadOnlyDictionary<string, string> tokens,
        IEnumerable<RecipeScheme>? custom = null)
    {
        string? T(string id) => tokens.TryGetValue(id, out string? v) ? ColorMath.Normalize(v) : null;

        string? text = T(DesignTokenIds.ColorTextPrimary);
        string? link = T(DesignTokenIds.ColorTextLink);
        List<ResolvedColorScheme> schemes = [];

        void Add(string id, string? background, string? foreground)
        {
            if (background is null)
            {
                return;
            }

            string name = BuiltIn.First(b => b.Id == id).Name;
            schemes.Add(Derive(id, name, builtIn: true, background, foreground, link));
        }

        Add("page", T(DesignTokenIds.ColorSurfacePage), text);
        Add("surface", T(DesignTokenIds.ColorSurfacePrimary), text);
        Add("soft", T(DesignTokenIds.ColorSurfaceSecondary), text);
        Add("muted", T(DesignTokenIds.ColorSurfaceMuted), text);
        Add("light", "#FFFFFF", text is not null && !ColorMath.IsDark(text) ? null : text);
        Add("brand", T(DesignTokenIds.ColorPrimary), T(DesignTokenIds.ColorButtonPrimaryFg));
        Add("brand-secondary", T(DesignTokenIds.ColorSecondary), null);
        Add("accent", T(DesignTokenIds.ColorAccent), T(DesignTokenIds.ColorAccentForeground));
        Add("dark", T(DesignTokenIds.ColorSurfaceInverse), T(DesignTokenIds.ColorTextInverse));
        Add("success", T(DesignTokenIds.ColorStatusSuccess), null);
        Add("warning", T(DesignTokenIds.ColorStatusWarning), null);
        Add("error", T(DesignTokenIds.ColorStatusError), null);

        foreach (RecipeScheme scheme in custom ?? [])
        {
            if (IsValidId(scheme.Id) && !IsBuiltIn(scheme.Id) && ColorMath.Normalize(scheme.Background) is { } background &&
                schemes.All(s => s.Id != scheme.Id))
            {
                schemes.Add(Derive(scheme.Id, scheme.Name, builtIn: false, background, ColorMath.Normalize(scheme.Foreground), link));
            }
        }

        return schemes;
    }

    /// <summary>
    /// Derives a scheme from its background. A chosen foreground is kept when readable, otherwise moved
    /// (same hue) until it reaches 4.5:1; muted text and links are derived and held to 4.5:1 as well.
    /// </summary>
    public static ResolvedColorScheme Derive(string id, string name, bool builtIn, string background, string? foreground, string? themeLink)
    {
        string bg = ColorMath.Normalize(background) ?? throw new ArgumentException("Not a colour.", nameof(background));
        string fg = ColorMath.EnsureContrast(foreground ?? ColorMath.BestOn(bg), bg, 4.5);
        string muted = ColorMath.EnsureContrast(ColorMath.Mix(fg, bg, 0.3), bg, 4.5);

        // The theme's link colour where it reads on this background (light schemes), else the text colour
        // (links on brand and dark backgrounds are told apart by their underline, not their colour).
        string linkColour = themeLink is not null && ColorMath.Contrast(themeLink, bg) >= 4.5 ? themeLink : fg;
        string border = ColorMath.Mix(bg, fg, ColorMath.IsDark(bg) ? 0.3 : 0.2);
        string hover = ColorMath.Shade(bg, 0.08);

        SchemeContrastCheck[] checks =
        [
            Check("text", fg, bg, 4.5, blocking: true),
            Check("muted", muted, bg, 4.5, blocking: false),
            Check("link", linkColour, bg, 4.5, blocking: false),
            Check("border", border, bg, 3, blocking: false),
        ];

        return new ResolvedColorScheme(id, string.IsNullOrWhiteSpace(name) ? id : name.Trim(), builtIn, bg, fg, muted, linkColour, border, hover, checks);
    }

    private static SchemeContrastCheck Check(string pair, string fg, string bg, double required, bool blocking) =>
        new(pair, Math.Round(ColorMath.Contrast(fg, bg), 2), required, blocking);

    /// <summary>Custom variable names of one scheme value, e.g. <c>--umbfy-scheme-brand-bg</c>.</summary>
    public static string Var(string id, string part) => "--umbfy-scheme-" + id + "-" + part;

    /// <summary>The variables of every scheme (declarations only, for a theme's root block).</summary>
    public static string Declarations(IEnumerable<ResolvedColorScheme> schemes)
    {
        StringBuilder css = new();
        foreach (ResolvedColorScheme s in schemes)
        {
            css.Append(Var(s.Id, "bg")).Append(':').Append(s.Background).Append(';')
                .Append(Var(s.Id, "fg")).Append(':').Append(s.Foreground).Append(';')
                .Append(Var(s.Id, "muted")).Append(':').Append(s.Muted).Append(';')
                .Append(Var(s.Id, "link")).Append(':').Append(s.Link).Append(';')
                .Append(Var(s.Id, "border")).Append(':').Append(s.Border).Append(';')
                .Append(Var(s.Id, "hover")).Append(':').Append(s.Hover).Append(';');
        }

        return css.ToString();
    }

    /// <summary>
    /// The class that applies a custom scheme. Built-in schemes have theirs in the component stylesheet; custom
    /// ones only exist in the theme that defines them.
    /// </summary>
    public static string ClassRule(string id) =>
        ".umbfy-scheme--" + id + "{" + string.Join(';', Parts.Select(p => "--umbfy-s-" + p + ":var(" + Var(id, p) + ")")) + "}";

    /// <summary>The value parts of a scheme, in declaration order.</summary>
    public static IReadOnlyList<string> Parts { get; } = ["bg", "fg", "muted", "link", "border", "hover"];

    internal static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    [GeneratedRegex("^[a-z][a-z0-9-]{1,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();
}

/// <summary>A custom colour scheme in a Theme Designer recipe (schema 2, optional).</summary>
public sealed class RecipeScheme
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>Background colour (hex).</summary>
    public string Background { get; init; } = "#FFFFFF";

    /// <summary>Text colour (hex). Empty picks black or white; an unreadable choice is adjusted to 4.5:1.</summary>
    public string? Foreground { get; init; }

    public RecipeScheme? Normalize()
    {
        string id = (Id ?? string.Empty).Trim().ToLowerInvariant();
        string? background = ColorMath.Normalize(Background);
        if (!ColorSchemes.IsValidId(id) || ColorSchemes.IsBuiltIn(id) || background is null)
        {
            return null;
        }

        string name = (Name ?? string.Empty).Trim();
        return new RecipeScheme
        {
            Id = id,
            Name = name.Length == 0 ? id : name[..Math.Min(name.Length, 40)],
            Background = background,
            Foreground = ColorMath.Normalize(Foreground),
        };
    }
}

/// <summary>The colour section of a recipe beyond the brand colours: custom schemes.</summary>
public sealed class RecipePalette
{
    public List<RecipeScheme>? Schemes { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => Schemes is not { Count: > 0 };

    public RecipePalette Normalize() => new()
    {
        Schemes = Schemes?.Select(s => s?.Normalize()).OfType<RecipeScheme>()
            .DistinctBy(s => s.Id, StringComparer.Ordinal)
            .Take(ColorSchemes.MaxCustom)
            .ToList() is { Count: > 0 } list ? list : null,
    };
}
