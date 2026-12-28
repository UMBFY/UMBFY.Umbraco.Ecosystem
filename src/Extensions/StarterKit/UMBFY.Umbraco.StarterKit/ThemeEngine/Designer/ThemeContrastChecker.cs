namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>A readability check of one colour pair.</summary>
/// <param name="Id">Stable id (<c>body-text</c>, <c>button-label</c>…).</param>
/// <param name="Label">What the editor sees, e.g. "Body text on the page background".</param>
/// <param name="Foreground">The text (or control) colour.</param>
/// <param name="Background">The colour behind it.</param>
/// <param name="Ratio">Measured WCAG contrast ratio.</param>
/// <param name="Required">Minimum ratio (4.5 for text, 3 for large text and controls).</param>
/// <param name="Field">The recipe colour that causes it (<c>colors.text</c>), or null for derived colours.</param>
/// <param name="Suggestion">The closest colour that passes, for a one-click fix.</param>
/// <param name="Blocking">True when the theme cannot be published like this.</param>
public sealed record ContrastCheck(
    string Id,
    string Label,
    string Foreground,
    string Background,
    double Ratio,
    double Required,
    string? Field,
    string? Suggestion,
    bool Blocking)
{
    public bool Passes => Ratio >= Required;
}

/// <summary>
/// Checks the colour pairs every page relies on against WCAG 2.2 AA. Colours the designer derives are
/// already adjusted to pass; failures therefore come from colours the editor picked explicitly, and each
/// comes with the nearest passing colour. Text on the page and on dark sections blocks publishing; the
/// rest are warnings.
/// </summary>
public static class ThemeContrastChecker
{
    public const double Text = 4.5;
    public const double LargeTextOrControl = 3;

    public static IReadOnlyList<ContrastCheck> Check(RecipeColors colors)
    {
        RecipeColors c = (colors ?? new RecipeColors()).Normalize();
        return Check(ThemeRecipeBuilder.BuildPalette(c), c);
    }

    internal static IReadOnlyList<ContrastCheck> Check(ThemeRecipeBuilder.Palette p, RecipeColors chosen)
    {
        List<ContrastCheck> checks =
        [
            Pair("body-text", "Body text on the page background", p.Text, p.Page, Text,
                chosen.Text is not null ? "colors.text" : chosen.Background.StartsWith('#') ? "colors.background" : null, blocking: true),
            Pair("heading-text", "Headings on the page background", p.Heading, p.Page, LargeTextOrControl,
                chosen.Heading is not null ? "colors.heading" : null, blocking: false),
            Pair("muted-text", "Small grey text (captions, dates) on the page", p.TextMuted, p.Page, Text, null, blocking: false),
            Pair("button-label", "Button labels on the primary colour", p.OnPrimary, p.Primary, Text, "colors.primary", blocking: false),
            Pair("links", "Links on the page background", p.Link, p.Page, Text, null, blocking: false),
            Pair("link-hover", "Hovered links on the page background", p.LinkHover, p.Page, Text,
                chosen.LinkHover is not null ? "colors.linkHover" : null, blocking: false),
            Pair("dark-sections", "Text on dark sections and the footer", p.OnDark, p.Dark, Text,
                chosen.Dark is not null ? "colors.dark" : null, blocking: true),
            Pair("primary-on-page", "Primary colour as an outline or icon on the page", p.Primary, p.Page, LargeTextOrControl, "colors.primary", blocking: false),
        ];
        return checks;
    }

    private const double SuggestionHeadroom = 1.2;

    private static ContrastCheck Pair(string id, string label, string fg, string bg, double required, string? field, bool blocking)
    {
        double ratio = ColorMath.Contrast(fg, bg);
        bool passes = ratio >= required;
        // Fixes aim a little above the minimum so the result reads comfortably, not just barely.
        double target = Math.Min(required * SuggestionHeadroom, 21);
        string? suggestion = passes || field is null
            ? null
            : field is "colors.background" or "colors.dark"
                ? ColorMath.EnsureContrast(bg, fg, target)
                : ColorMath.EnsureContrast(fg, bg, target);
        return new ContrastCheck(id, label, fg, bg, Math.Round(ratio, 2), required, passes ? null : field, suggestion, blocking && !passes);
    }
}
