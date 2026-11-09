namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Box-shadow tokens. Values are validated allowlisted expressions (never raw editor CSS).
/// </summary>
public sealed record ShadowScale(
    string None,
    string Small,
    string Medium,
    string Large,
    string Elevated)
{
    public static ShadowScale NeutralDefaults { get; } = new(
        None: "none",
        Small: "0px 1px 2px #0F172A1A",
        Medium: "0px 4px 8px #0F172A1F",
        Large: "0px 10px 24px #0F172A29",
        Elevated: "0px 16px 40px #0F172A33");

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.ShadowNone] = None,
            [DesignTokenIds.ShadowSmall] = Small,
            [DesignTokenIds.ShadowMedium] = Medium,
            [DesignTokenIds.ShadowLarge] = Large,
            [DesignTokenIds.ShadowElevated] = Elevated,
        };
}

/// <summary>
/// Named shadow presets.
/// </summary>
public enum ShadowPreset
{
    None = 0,
    Small = 1,
    Medium = 2,
    Large = 3,
    Elevated = 4,
}
