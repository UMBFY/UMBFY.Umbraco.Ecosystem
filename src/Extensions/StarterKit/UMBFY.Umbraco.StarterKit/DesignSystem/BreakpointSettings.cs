namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Responsive breakpoint tokens (min-width media queries).
/// </summary>
public sealed record BreakpointSettings(
    string Small,
    string Medium,
    string Large,
    string ExtraLarge)
{
    public static BreakpointSettings NeutralDefaults { get; } = new(
        Small: "40rem",
        Medium: "48rem",
        Large: "64rem",
        ExtraLarge: "80rem");

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.BreakpointSm] = Small,
            [DesignTokenIds.BreakpointMd] = Medium,
            [DesignTokenIds.BreakpointLg] = Large,
            [DesignTokenIds.BreakpointXl] = ExtraLarge,
        };
}
