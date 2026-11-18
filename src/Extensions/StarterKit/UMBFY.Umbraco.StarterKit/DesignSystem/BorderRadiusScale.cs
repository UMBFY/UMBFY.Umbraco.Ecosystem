namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Border radius tokens.
/// </summary>
public sealed record BorderRadiusScale(
    string None,
    string Small,
    string Medium,
    string Large,
    string ExtraLarge,
    string Pill)
{
    public static BorderRadiusScale NeutralDefaults { get; } = new(
        None: "0",
        Small: "0.25rem",
        Medium: "0.5rem",
        Large: "0.75rem",
        ExtraLarge: "1rem",
        Pill: "9999px");

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.RadiusNone] = None,
            [DesignTokenIds.RadiusSmall] = Small,
            [DesignTokenIds.RadiusMedium] = Medium,
            [DesignTokenIds.RadiusLarge] = Large,
            [DesignTokenIds.RadiusExtraLarge] = ExtraLarge,
            [DesignTokenIds.RadiusPill] = Pill,
        };
}

/// <summary>
/// Named radius presets.
/// </summary>
public enum BorderRadiusPreset
{
    None = 0,
    Small = 1,
    Medium = 2,
    Large = 3,
    ExtraLarge = 4,
    Pill = 5,
}
