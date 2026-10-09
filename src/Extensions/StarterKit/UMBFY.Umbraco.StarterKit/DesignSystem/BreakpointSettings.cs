namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Responsive breakpoint tokens (mobile-first min-width).
/// SK-00 sm/md/lg/xl preserved; SK-01 adds semantic Mobile/Tablet/Desktop/WideDesktop aliases.
/// Semantics: each value is the min-width where that named range begins.
/// </summary>
public sealed record BreakpointSettings(
    string Small,
    string Medium,
    string Large,
    string ExtraLarge,
    string? Mobile = null,
    string? Tablet = null,
    string? Desktop = null,
    string? WideDesktop = null)
{
    /// <summary>
    /// Defaults: Mobile &lt; 40rem (base), Tablet ≥ 40rem, Desktop ≥ 64rem, Wide ≥ 80rem.
    /// Small/Medium remain intermediate tablet steps for finer control.
    /// </summary>
    public static BreakpointSettings NeutralDefaults { get; } = new(
        Small: "40rem",
        Medium: "48rem",
        Large: "64rem",
        ExtraLarge: "80rem",
        Mobile: "0",
        Tablet: "40rem",
        Desktop: "64rem",
        WideDesktop: "80rem");

    public string ResolvedMobile => Mobile ?? "0";
    public string ResolvedTablet => Tablet ?? Small;
    public string ResolvedDesktop => Desktop ?? Large;
    public string ResolvedWideDesktop => WideDesktop ?? ExtraLarge;

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.BreakpointSm] = Small,
            [DesignTokenIds.BreakpointMd] = Medium,
            [DesignTokenIds.BreakpointLg] = Large,
            [DesignTokenIds.BreakpointXl] = ExtraLarge,
            [DesignTokenIds.BreakpointMobile] = ResolvedMobile,
            [DesignTokenIds.BreakpointTablet] = ResolvedTablet,
            [DesignTokenIds.BreakpointDesktop] = ResolvedDesktop,
            [DesignTokenIds.BreakpointWideDesktop] = ResolvedWideDesktop,
        };

    /// <summary>
    /// Ordered ascending min-widths for mobile-first media query generation (excludes 0/mobile base).
    /// </summary>
    public IReadOnlyList<(string Id, string MinWidth)> AscendingNamedBreakpoints()
    {
        List<(string Id, string MinWidth)> list =
        [
            (DesignTokenIds.BreakpointTablet, ResolvedTablet),
            (DesignTokenIds.BreakpointSm, Small),
            (DesignTokenIds.BreakpointMd, Medium),
            (DesignTokenIds.BreakpointDesktop, ResolvedDesktop),
            (DesignTokenIds.BreakpointLg, Large),
            (DesignTokenIds.BreakpointWideDesktop, ResolvedWideDesktop),
            (DesignTokenIds.BreakpointXl, ExtraLarge),
        ];

        return list
            .Where(item => !string.Equals(item.MinWidth, "0", StringComparison.Ordinal))
            .GroupBy(item => item.MinWidth, StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(item => ParseRem(item.MinWidth))
            .ToArray();
    }

    private static double ParseRem(string value)
    {
        if (value.EndsWith("rem", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(value[..^3], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double rem))
        {
            return rem;
        }

        if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(value[..^2], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out double px))
        {
            return px / 16d;
        }

        return 0;
    }
}

/// <summary>
/// Semantic breakpoint identifiers for responsive overrides.
/// </summary>
public enum BreakpointName
{
    Mobile = 0,
    Tablet = 1,
    Desktop = 2,
    WideDesktop = 3,
}
