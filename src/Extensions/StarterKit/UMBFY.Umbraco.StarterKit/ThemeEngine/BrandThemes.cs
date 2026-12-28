using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Built-in brand themes that ship with the starter sites. Each one is a complete, validated
/// token set (system font stacks only — no third-party font loading) and can be used on any site.
/// </summary>
public static class BrandThemeIds
{
    public const string Studio = "umbfy.theme.studio";
    public const string Launch = "umbfy.theme.launch";
    public const string Harbor = "umbfy.theme.harbor";
    public const string Advisor = "umbfy.theme.advisor";

    public static IReadOnlyList<string> All { get; } = [Studio, Launch, Harbor, Advisor];
}

public sealed class BrandThemeProvider : IThemeProvider
{
    private const string SerifStack = "ui-serif, Georgia, Cambria, \"Times New Roman\", Times, serif";
    private const string TransitionalStack = "\"Iowan Old Style\", \"Palatino Linotype\", \"URW Palladio L\", P052, Georgia, serif";
    private const string GeometricStack = "Avenir, Montserrat, Corbel, \"URW Gothic\", source-sans-pro, system-ui, sans-serif";
    private const string HumanistStack = "Seravek, \"Gill Sans Nova\", Ubuntu, Calibri, \"DejaVu Sans\", source-sans-pro, system-ui, sans-serif";

    public IEnumerable<ThemeDefinition> GetThemes() => All();

    public static IReadOnlyList<ThemeDefinition> All() =>
    [
        Studio(),
        Launch(),
        Harbor(),
        Advisor(),
    ];

    /// <summary>Agency / creative studio: editorial serif headings, ink and a confident orange.</summary>
    public static ThemeDefinition Studio() => Create(
        BrandThemeIds.Studio,
        "Studio",
        "Editorial and confident — serif headlines, ink surfaces and a bold orange accent. Made for agencies and creative studios.",
        new Palette(
            Primary: "#C2410C", PrimaryHover: "#9A3412", Secondary: "#44403C", Accent: "#0F766E",
            Page: "#FAFAF7", Surface: "#FFFFFF", SurfaceSecondary: "#F3F1EC", Muted: "#E7E5E4", Inverse: "#111111",
            Text: "#111111", TextSecondary: "#3F3F46", TextMuted: "#6B6B6B", Border: "#D6D3D1", BorderSubtle: "#E7E5E4"),
        headingFamily: SerifStack,
        bodyFamily: TypographyScale.SystemSansStack,
        radii: new BorderRadiusScale("0", "2px", "4px", "6px", "8px", "9999px"),
        displayXl: "clamp(2.75rem, 5vw + 1rem, 4.5rem)",
        displayL: "clamp(2.25rem, 3.5vw + 1rem, 3.5rem)",
        headingWeight: 600);

    /// <summary>SaaS / product: friendly indigo, soft rounded cards, geometric type.</summary>
    public static ThemeDefinition Launch() => Create(
        BrandThemeIds.Launch,
        "Launch",
        "Bright and modern — indigo and violet, generous rounded cards and geometric type. Made for SaaS and product launches.",
        new Palette(
            Primary: "#4F46E5", PrimaryHover: "#4338CA", Secondary: "#6366F1", Accent: "#7C3AED",
            Page: "#FFFFFF", Surface: "#FFFFFF", SurfaceSecondary: "#F5F3FF", Muted: "#EDE9FE", Inverse: "#1E1B4B",
            Text: "#111827", TextSecondary: "#374151", TextMuted: "#6B7280", Border: "#DDD6FE", BorderSubtle: "#EDE9FE"),
        headingFamily: GeometricStack,
        bodyFamily: TypographyScale.SystemSansStack,
        radii: new BorderRadiusScale("0", "0.375rem", "0.75rem", "1rem", "1.5rem", "9999px"),
        displayXl: "clamp(2.5rem, 4.5vw + 1rem, 4rem)",
        displayL: "clamp(2rem, 3vw + 1rem, 3rem)",
        headingWeight: 800);

    /// <summary>Local business: warm surfaces, deep teal and amber, humanist type.</summary>
    public static ThemeDefinition Harbor() => Create(
        BrandThemeIds.Harbor,
        "Harbor",
        "Warm and approachable — deep teal, amber highlights and soft cream surfaces. Made for local businesses, clinics and trades.",
        new Palette(
            Primary: "#0F766E", PrimaryHover: "#115E59", Secondary: "#57534E", Accent: "#B45309",
            Page: "#FFFBF5", Surface: "#FFFFFF", SurfaceSecondary: "#F5EEE3", Muted: "#EADFCF", Inverse: "#17302D",
            Text: "#1C1917", TextSecondary: "#44403C", TextMuted: "#78716C", Border: "#E2D6C3", BorderSubtle: "#EFE6D8"),
        headingFamily: HumanistStack,
        bodyFamily: HumanistStack,
        radii: new BorderRadiusScale("0", "0.375rem", "0.625rem", "0.875rem", "1.25rem", "9999px"),
        displayXl: "clamp(2.25rem, 4vw + 1rem, 3.5rem)",
        displayL: "clamp(1.875rem, 2.5vw + 1rem, 2.75rem)",
        headingWeight: 700);

    /// <summary>Consultant / professional services: navy and gold, classic serif, restrained radius.</summary>
    public static ThemeDefinition Advisor() => Create(
        BrandThemeIds.Advisor,
        "Advisor",
        "Trustworthy and calm — navy, a touch of gold and classic serif headings. Made for consultants, finance and legal firms.",
        new Palette(
            Primary: "#1E3A5F", PrimaryHover: "#16304F", Secondary: "#475569", Accent: "#A16207",
            Page: "#FFFFFF", Surface: "#FFFFFF", SurfaceSecondary: "#F4F6F9", Muted: "#E2E8F0", Inverse: "#0B1B2E",
            Text: "#0F172A", TextSecondary: "#334155", TextMuted: "#64748B", Border: "#CBD5E1", BorderSubtle: "#E2E8F0"),
        headingFamily: TransitionalStack,
        bodyFamily: TypographyScale.SystemSansStack,
        radii: new BorderRadiusScale("0", "2px", "0.25rem", "0.375rem", "0.5rem", "9999px"),
        displayXl: "clamp(2.25rem, 4vw + 1rem, 3.75rem)",
        displayL: "clamp(1.875rem, 2.5vw + 1rem, 2.875rem)",
        headingWeight: 600);

    private sealed record Palette(
        string Primary,
        string PrimaryHover,
        string Secondary,
        string Accent,
        string Page,
        string Surface,
        string SurfaceSecondary,
        string Muted,
        string Inverse,
        string Text,
        string TextSecondary,
        string TextMuted,
        string Border,
        string BorderSubtle);

    private static ThemeDefinition Create(
        string id,
        string name,
        string description,
        Palette p,
        string headingFamily,
        string bodyFamily,
        BorderRadiusScale radii,
        string displayXl,
        string displayL,
        int headingWeight)
    {
        ColorPalette light = new(
            Background: p.Page,
            Surface: p.Surface,
            Foreground: p.Text,
            Muted: p.TextMuted,
            Border: p.Border,
            Accent: p.Accent,
            AccentForeground: "#FFFFFF",
            Brand: new BrandColorTokens(p.Primary, p.PrimaryHover, p.PrimaryHover, p.Secondary, p.Text, p.Accent, p.Accent),
            Surfaces: new SurfaceColorTokens(p.Page, p.Surface, p.SurfaceSecondary, p.Surface, p.Muted, p.Inverse),
            Text: new TextColorTokens(p.Text, p.TextSecondary, p.TextMuted, "#FFFFFF", p.Primary, p.PrimaryHover),
            Borders: new BorderColorTokens(p.Border, p.TextMuted, p.BorderSubtle, p.Primary),
            Status: StatusColorTokens.NeutralDefaults,
            Buttons: null);

        ColorPalette neutralDark = ColorPalette.NeutralDarkDefaults;
        ColorPalette dark = neutralDark with
        {
            Surfaces = new SurfaceColorTokens(p.Inverse, Mix(p.Inverse), Mix(p.Inverse), Mix(p.Inverse), Mix(p.Inverse), "#F8FAFC"),
        };

        TypographyScale baseType = TypographyScale.NeutralDefaults;
        Dictionary<string, TypographyRole> roles = new(baseType.ResolvedRoles, StringComparer.Ordinal);
        roles[DesignTokenIds.TypeDisplayXl] = roles[DesignTokenIds.TypeDisplayXl] with { FontSize = displayXl, FontWeight = headingWeight, LetterSpacing = "-0.02em" };
        roles[DesignTokenIds.TypeDisplayL] = roles[DesignTokenIds.TypeDisplayL] with { FontSize = displayL, FontWeight = headingWeight, LetterSpacing = "-0.015em" };
        foreach (string heading in new[] { DesignTokenIds.TypeH1, DesignTokenIds.TypeH2, DesignTokenIds.TypeH3, DesignTokenIds.TypeH4 })
        {
            roles[heading] = roles[heading] with { FontWeight = headingWeight };
        }

        TypographyScale typography = baseType with
        {
            SansFamily = bodyFamily,
            DisplayFamily = headingFamily,
            BodyFamily = bodyFamily,
            HeadingFamily = headingFamily,
            BoldWeight = Math.Max(headingWeight, 600),
            BaseLineHeight = "1.6",
            Roles = roles,
        };

        DesignTokens tokens = DesignTokens.CreateNeutralDefaults() with
        {
            Colors = light,
            DarkColors = dark,
            Typography = typography,
            Radii = radii,
            FocusRingColor = p.Primary,
        };

        ThemeConfiguration neutral = ThemeConfiguration.CreateNeutral();
        ThemeConfiguration configuration = neutral with { ThemeId = id, Tokens = tokens };
        ThemeMetadata metadata = ThemeMetadata.Neutral with
        {
            Id = id,
            Name = name,
            Description = description,
            SupportedCapabilities = ["section", "content", "button", "site"],
        };

        return new ThemeDefinition(metadata, configuration);
    }

    // Slightly lifted surface for dark mode cards (blend toward white ~8%).
    private static string Mix(string hex)
    {
        int r = Convert.ToInt32(hex.Substring(1, 2), 16);
        int g = Convert.ToInt32(hex.Substring(3, 2), 16);
        int b = Convert.ToInt32(hex.Substring(5, 2), 16);
        static int Lift(int c) => Math.Min(255, c + (int)((255 - c) * 0.08));
        return $"#{Lift(r):X2}{Lift(g):X2}{Lift(b):X2}";
    }
}
