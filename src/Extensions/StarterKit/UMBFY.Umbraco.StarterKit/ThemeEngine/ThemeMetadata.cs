namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Immutable theme identity and descriptive metadata.
/// </summary>
public sealed record ThemeMetadata(
    string Id,
    string Name,
    string Version,
    string? ParentThemeId,
    string Description)
{
    public static ThemeMetadata Neutral { get; } = new(
        Id: StarterKitConstants.DefaultThemeId,
        Name: "Neutral",
        Version: "1.0.0",
        ParentThemeId: null,
        Description: "Neutral default theme for foundation testing. Not branded to UMBFY company colors.");
}
