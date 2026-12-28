using System.Globalization;

namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Typography tokens. SK-00 fields are preserved; SK-01 adds families, roles, and fluid sizing.
/// Defaults prefer system font stacks (no embedded licensed fonts).
/// </summary>
public sealed record TypographyScale(
    string SansFamily,
    string DisplayFamily,
    string BaseSize,
    string LargeSize,
    string ExtraLargeSize,
    int RegularWeight,
    int BoldWeight,
    string BaseLineHeight,
    string? BodyFamily = null,
    string? HeadingFamily = null,
    string? MonoFamily = null,
    IReadOnlyDictionary<string, TypographyRole>? Roles = null)
{
    public const string SystemSansStack =
        "system-ui, -apple-system, \"Segoe UI\", Roboto, \"Helvetica Neue\", Arial, sans-serif";

    public const string SystemMonoStack =
        "ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, \"Liberation Mono\", \"Courier New\", monospace";

    public static TypographyScale NeutralDefaults { get; } = CreateNeutral();

    public string ResolvedBodyFamily => BodyFamily ?? SansFamily;

    public string ResolvedHeadingFamily => HeadingFamily ?? DisplayFamily;

    public string ResolvedMonoFamily => MonoFamily ?? SystemMonoStack;

    public IReadOnlyDictionary<string, TypographyRole> ResolvedRoles =>
        Roles ?? CreateNeutralRoles(BaseSize, LargeSize, ExtraLargeSize, RegularWeight, BoldWeight, BaseLineHeight);

    public static TypographyScale CreateNeutral() =>
        new(
            SansFamily: SystemSansStack,
            DisplayFamily: SystemSansStack,
            BaseSize: "1rem",
            LargeSize: "1.125rem",
            ExtraLargeSize: "1.5rem",
            RegularWeight: 400,
            BoldWeight: 700,
            BaseLineHeight: "1.5",
            BodyFamily: SystemSansStack,
            HeadingFamily: SystemSansStack,
            MonoFamily: SystemMonoStack,
            Roles: CreateNeutralRoles("1rem", "1.125rem", "1.5rem", 400, 700, "1.5"));

    public static IReadOnlyDictionary<string, TypographyRole> CreateNeutralRoles(
        string bodySize,
        string bodyLarge,
        string displayBase,
        int regular,
        int bold,
        string lineHeight) =>
        new Dictionary<string, TypographyRole>(StringComparer.Ordinal)
        {
            [DesignTokenIds.TypeDisplayXl] = new("clamp(2.25rem, 4vw + 1rem, 3.5rem)", bold, "1.1", "0", null, "none"),
            [DesignTokenIds.TypeDisplayL] = new("clamp(1.875rem, 2.5vw + 1rem, 2.75rem)", bold, "1.15", "0", null, "none"),
            [DesignTokenIds.TypeH1] = new("clamp(1.75rem, 1.5vw + 1rem, 2.25rem)", bold, "1.2", "-0.01em", null, "none"),
            [DesignTokenIds.TypeH2] = new("clamp(1.5rem, 1vw + 1rem, 1.875rem)", bold, "1.25", "-0.01em", null, "none"),
            [DesignTokenIds.TypeH3] = new("1.5rem", bold, "1.3", "0", null, "none"),
            [DesignTokenIds.TypeH4] = new("1.25rem", bold, "1.35", "0", null, "none"),
            [DesignTokenIds.TypeH5] = new("1.125rem", bold, "1.4", "0", null, "none"),
            [DesignTokenIds.TypeH6] = new("1rem", bold, "1.4", "0.01em", "uppercase", "none"),
            [DesignTokenIds.TypeBodyLarge] = new(bodyLarge, regular, lineHeight, "0", null, "none"),
            [DesignTokenIds.TypeBody] = new(bodySize, regular, lineHeight, "0", null, "none"),
            [DesignTokenIds.TypeBodySmall] = new("0.875rem", regular, "1.45", "0", null, "none"),
            [DesignTokenIds.TypeCaption] = new("0.75rem", regular, "1.4", "0.01em", null, "none"),
            [DesignTokenIds.TypeLabel] = new("0.875rem", bold, "1.3", "0.02em", "uppercase", "none"),
            [DesignTokenIds.TypeButton] = new("0.9375rem", bold, "1.2", "0.01em", null, "none"),
        };

    public IReadOnlyDictionary<string, string> ToTokenMap()
    {
        Dictionary<string, string> map = new(StringComparer.Ordinal)
        {
            [DesignTokenIds.FontFamilySans] = SansFamily,
            [DesignTokenIds.FontFamilyDisplay] = DisplayFamily,
            [DesignTokenIds.FontFamilyBody] = ResolvedBodyFamily,
            [DesignTokenIds.FontFamilyHeading] = ResolvedHeadingFamily,
            [DesignTokenIds.FontFamilyMono] = ResolvedMonoFamily,
            [DesignTokenIds.FontSizeBase] = BaseSize,
            [DesignTokenIds.FontSizeLg] = LargeSize,
            [DesignTokenIds.FontSizeXl] = ExtraLargeSize,
            [DesignTokenIds.FontWeightRegular] = RegularWeight.ToString(CultureInfo.InvariantCulture),
            [DesignTokenIds.FontWeightBold] = BoldWeight.ToString(CultureInfo.InvariantCulture),
            [DesignTokenIds.LineHeightBase] = BaseLineHeight,
        };

        foreach ((string roleId, TypographyRole role) in ResolvedRoles.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            map[$"{roleId}.size"] = role.FontSize;
            map[$"{roleId}.weight"] = role.FontWeight.ToString(CultureInfo.InvariantCulture);
            map[$"{roleId}.line-height"] = role.LineHeight;
            map[$"{roleId}.letter-spacing"] = role.LetterSpacing;
            if (!string.IsNullOrWhiteSpace(role.TextTransform))
            {
                map[$"{roleId}.text-transform"] = role.TextTransform!;
            }

            if (!string.IsNullOrWhiteSpace(role.TextDecoration))
            {
                map[$"{roleId}.text-decoration"] = role.TextDecoration!;
            }
        }

        return map;
    }
}

/// <summary>
/// A named typography role (display, heading, body, etc.).
/// </summary>
public sealed record TypographyRole(
    string FontSize,
    int FontWeight,
    string LineHeight,
    string LetterSpacing,
    string? TextTransform,
    string? TextDecoration);
