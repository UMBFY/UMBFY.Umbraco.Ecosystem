using System.Globalization;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Shared CSS value validators for design tokens. Never treat unvalidated strings as safe CSS.
/// </summary>
public static partial class CssValueValidation
{
    private static readonly Regex HexColor = HexColorPattern();
    private static readonly Regex RgbaColor = RgbaColorPattern();
    private static readonly Regex CssLength = CssLengthPattern();
    private static readonly Regex CssTime = CssTimePattern();
    private static readonly Regex CssEasing = CssEasingPattern();
    private static readonly Regex CssShadow = CssShadowPattern();
    private static readonly Regex CssClamp = CssClampPattern();
    private static readonly Regex FontStack = FontStackPattern();

    public static bool IsColor(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        (HexColor.IsMatch(value) ||
         RgbaColor.IsMatch(value) ||
         string.Equals(value, "transparent", StringComparison.OrdinalIgnoreCase) ||
         string.Equals(value, "currentColor", StringComparison.OrdinalIgnoreCase));

    public static bool IsCssLength(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        (CssLength.IsMatch(value) || string.Equals(value, "0", StringComparison.Ordinal));

    public static bool IsCssTime(string? value) =>
        !string.IsNullOrWhiteSpace(value) && CssTime.IsMatch(value);

    public static bool IsCssEasing(string? value) =>
        !string.IsNullOrWhiteSpace(value) && CssEasing.IsMatch(value);

    public static bool IsBoxShadow(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        (string.Equals(value, "none", StringComparison.OrdinalIgnoreCase) || CssShadow.IsMatch(value));

    public static bool IsFontSize(string? value) =>
        IsCssLength(value) || (!string.IsNullOrWhiteSpace(value) && CssClamp.IsMatch(value));

    public static bool IsFontStack(string? value) =>
        !string.IsNullOrWhiteSpace(value) && FontStack.IsMatch(value) && !value.Contains('{', StringComparison.Ordinal);

    public static bool IsTokenReference(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        value.StartsWith('{') &&
        value.EndsWith('}');

    /// <summary>
    /// Rejects values that look like script/CSS injection rather than token ids or approved literals.
    /// Token references of the form <c>{token.id}</c> are allowed.
    /// </summary>
    public static bool ContainsUnsafeCss(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }

        if (IsTokenReference(value))
        {
            return false;
        }

        return value.Contains('<', StringComparison.Ordinal) ||
               value.Contains('>', StringComparison.Ordinal) ||
               value.Contains('{', StringComparison.Ordinal) ||
               value.Contains('}', StringComparison.Ordinal) ||
               value.Contains("javascript:", StringComparison.OrdinalIgnoreCase) ||
               value.Contains("expression(", StringComparison.OrdinalIgnoreCase) ||
               value.Contains('\n') ||
               value.Contains('\r');
    }

    public static string? TryGetTokenReferenceId(string? value)
    {
        if (!IsTokenReference(value))
        {
            return null;
        }

        return value![1..^1].Trim();
    }

    /// <summary>
    /// Approximate relative luminance for #RGB / #RRGGBB (sRGB). Returns null when not hex.
    /// </summary>
    public static double? TryGetRelativeLuminance(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex) || !HexColor.IsMatch(hex))
        {
            return null;
        }

        string normalized = hex[1..];
        if (normalized.Length == 3)
        {
            normalized = string.Concat(normalized.Select(c => $"{c}{c}"));
        }

        double r = Convert.ToInt32(normalized[..2], 16) / 255d;
        double g = Convert.ToInt32(normalized[2..4], 16) / 255d;
        double b = Convert.ToInt32(normalized[4..6], 16) / 255d;
        return (0.2126 * Linearize(r)) + (0.7152 * Linearize(g)) + (0.0722 * Linearize(b));
    }

    public static double? TryGetContrastRatio(string foregroundHex, string backgroundHex)
    {
        double? l1 = TryGetRelativeLuminance(foregroundHex);
        double? l2 = TryGetRelativeLuminance(backgroundHex);
        if (l1 is null || l2 is null)
        {
            return null;
        }

        double lighter = Math.Max(l1.Value, l2.Value);
        double darker = Math.Min(l1.Value, l2.Value);
        return (lighter + 0.05d) / (darker + 0.05d);
    }

    public static bool MeetsWcagAaNormalText(string foregroundHex, string backgroundHex) =>
        TryGetContrastRatio(foregroundHex, backgroundHex) is >= 4.5;

    private static double Linearize(double channel) =>
        channel <= 0.03928d
            ? channel / 12.92d
            : Math.Pow((channel + 0.055d) / 1.055d, 2.4d);

    public static string FormatRatio(double ratio) =>
        ratio.ToString("0.00", CultureInfo.InvariantCulture);

    [GeneratedRegex("^#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})$", RegexOptions.CultureInvariant)]
    private static partial Regex HexColorPattern();

    [GeneratedRegex(
        @"^rgba?\(\s*\d{1,3}\s*,\s*\d{1,3}\s*,\s*\d{1,3}(\s*,\s*(0|1|0?\.\d+))?\s*\)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex RgbaColorPattern();

    [GeneratedRegex(@"^\d+(\.\d+)?(px|rem|em|%)$", RegexOptions.CultureInvariant)]
    private static partial Regex CssLengthPattern();

    [GeneratedRegex(@"^\d+(\.\d+)?(ms|s)$", RegexOptions.CultureInvariant)]
    private static partial Regex CssTimePattern();

    [GeneratedRegex(
        @"^(ease|linear|ease-in|ease-out|ease-in-out|cubic-bezier\(\s*-?\d+(\.\d+)?\s*,\s*-?\d+(\.\d+)?\s*,\s*-?\d+(\.\d+)?\s*,\s*-?\d+(\.\d+)?\s*\))$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CssEasingPattern();

    // Limited allowlist shape: optional inset + 2-4 lengths + optional color (hex/rgba/named none already handled)
    [GeneratedRegex(
        @"^(inset\s+)?(-?\d+(\.\d+)?(px|rem|em)\s+){2,4}(#([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6}|[0-9A-Fa-f]{8})|rgba?\([^)]+\)|transparent)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CssShadowPattern();

    [GeneratedRegex(
        @"^clamp\(\s*\d+(\.\d+)?(px|rem|em)\s*,\s*[^,{}]+\s*,\s*\d+(\.\d+)?(px|rem|em)\s*\)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex CssClampPattern();

    [GeneratedRegex(@"^[\w\s""',\-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex FontStackPattern();
}
