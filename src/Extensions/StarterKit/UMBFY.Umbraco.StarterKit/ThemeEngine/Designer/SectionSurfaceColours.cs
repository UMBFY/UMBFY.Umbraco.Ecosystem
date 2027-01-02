using System.Globalization;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// The section surface picker keeps the existing string-valued scheme field: a scheme id, a literal hex
/// colour, or a shade reference (shade:&lt;scheme id or hex&gt;:&lt;step&gt;). Theme shades are resolved from the
/// current theme; custom shades retain their original base colour. All new surfaces use the same colour
/// scheme and contrast pipeline as the existing theme schemes.
/// </summary>
public static class SectionSurfaceColours
{
    private const string Prefix = "umbfy-generated-section-background-";

    // Percent mixed towards white (+) or black (-). Keep in step with the client swatch scale.
    private static readonly IReadOnlyDictionary<int, int> Steps = new Dictionary<int, int>
    {
        [50] = 95, [100] = 90, [200] = 70, [300] = 40, [400] = 20, [500] = 0,
        [600] = -15, [700] = -30, [800] = -50, [900] = -70, [950] = -85,
    };

    public static string? Normalize(string? raw)
    {
        string value = (raw ?? string.Empty).Trim().ToLowerInvariant();
        if (BaseColour(value) is { } direct)
        {
            return direct;
        }

        string[] parts = value.Split(':');
        if (parts.Length != 3 || parts[0] != "shade" || BaseColour(parts[1]) is not { } basis ||
            !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int step) ||
            !Steps.ContainsKey(step))
        {
            return null;
        }

        return step == 500 ? basis : $"shade:{basis}:{step}";
    }

    private static string? BaseColour(string value) =>
        value.StartsWith('#') && value.Length is 4 or 7 && value[1..].All(Uri.IsHexDigit) ? ColorMath.Normalize(value)
        : ColorSchemes.IsValidId(value) ? value : null;

    public static bool IsGenerated(string? value) =>
        value is not null && (value.StartsWith('#') || value.StartsWith("shade:", StringComparison.Ordinal));

    /// <summary>
    /// Whether the scheme generated for a hex background (<see cref="SchemeId"/> of <c>#1e3a8a</c>) is a dark one,
    /// read from the colour in its id. False for every other id, whose darkness the built-in list decides.
    /// </summary>
    public static bool IsDarkLiteral(string? schemeId)
    {
        const string literal = Prefix + "literal-";
        return schemeId is not null
            && schemeId.StartsWith(literal, StringComparison.Ordinal)
            && schemeId.Length == literal.Length + 6
            && ColorMath.Normalize("#" + schemeId[literal.Length..]) is { } hex
            && ColorMath.IsDark(hex);
    }

    /// <summary>Only normalized values enter CSS; the reserved prefix is longer than any authored scheme id.</summary>
    public static string SchemeId(string value)
    {
        string clean = Normalize(value) ?? "page";
        if (!IsGenerated(clean))
        {
            return clean;
        }

        if (clean.StartsWith('#'))
        {
            return Prefix + "literal-" + clean[1..].ToLowerInvariant();
        }

        string[] parts = clean.Split(':');
        string basis = parts[1].StartsWith('#') ? "literal-" + parts[1][1..].ToLowerInvariant() : "scheme-" + parts[1];
        return Prefix + "shade-" + basis + "-" + parts[2];
    }

    public static ResolvedColorScheme? Resolve(string? value, IReadOnlyList<ResolvedColorScheme> schemes)
    {
        string? normalized = Normalize(value);
        if (normalized is null)
        {
            return null;
        }

        if (!IsGenerated(normalized))
        {
            return schemes.FirstOrDefault(s => s.Id == normalized);
        }

        string basis = normalized;
        int percent = 0;
        if (normalized.StartsWith("shade:", StringComparison.Ordinal))
        {
            string[] parts = normalized.Split(':');
            basis = parts[1];
            percent = Steps[int.Parse(parts[2], CultureInfo.InvariantCulture)];
        }

        string? color = basis.StartsWith('#') ? basis : schemes.FirstOrDefault(s => s.Id == basis)?.Background;
        if (color is null)
        {
            return null;
        }

        string background = Mix(color, percent);
        string? link = schemes.FirstOrDefault(s => s.Id == "page")?.Link;
        return ColorSchemes.Derive(SchemeId(normalized), normalized, false, background, null, link);
    }

    private static string Mix(string color, int percent)
    {
        (double r, double g, double b) = ColorMath.ToRgb(color);
        int target = percent < 0 ? 0 : 255;
        double amount = Math.Abs(percent) / 100d;
        // Match the existing client swatch mixer (Math.round, with positive RGB channels).
        double Channel(double channel) => Math.Floor(channel + ((target - channel) * amount) + 0.5);
        return ColorMath.FromRgb(Channel(r), Channel(g), Channel(b));
    }

    /// <summary>Emit only surfaces actually used by a section; they never consume the theme's custom palette slots.</summary>
    public static IReadOnlyList<ResolvedColorScheme> For(RecipeSections? sections, IReadOnlyList<ResolvedColorScheme> schemes) =>
        SectionStyleCatalog.Resolved(sections)
            .SelectMany(s => new[] { s.Scheme, s.GradientFrom, s.GradientTo })
            .Where(IsGenerated)
            .Select(value => Resolve(value, schemes))
            .OfType<ResolvedColorScheme>()
            .DistinctBy(s => s.Id)
            .ToArray();
}
