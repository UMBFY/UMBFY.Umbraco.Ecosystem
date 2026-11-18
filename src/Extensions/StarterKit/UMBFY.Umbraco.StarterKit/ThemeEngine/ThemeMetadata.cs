namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Immutable theme identity and descriptive metadata.
/// SK-00 fields preserved; SK-02 adds optional lifecycle/compatibility metadata.
/// </summary>
public sealed record ThemeMetadata(
    string Id,
    string Name,
    string Version,
    string? ParentThemeId,
    string Description,
    string? Category = null,
    string? Publisher = null,
    string? SupportedStarterKitVersionRange = null,
    IReadOnlyList<string>? SupportedCapabilities = null,
    string? DefaultColorScheme = null,
    IReadOnlyList<string>? AvailableColorSchemes = null,
    bool IsBuiltIn = false)
{
    public static ThemeMetadata Neutral { get; } = new(
        Id: StarterKitConstants.DefaultThemeId,
        Name: "Neutral",
        Version: "1.0.0",
        ParentThemeId: null,
        Description: "Neutral default theme for foundation testing. Not branded to UMBFY company colors.",
        Category: ThemeConstants.ThemeCategoryBuiltIn,
        Publisher: "UMBFY",
        SupportedStarterKitVersionRange: "[0.2.0,2.0.0)", // includes SK-02/SK-03 package range
        SupportedCapabilities: ["section", "content", "button"],
        DefaultColorScheme: ThemeConfiguration.ColorSchemeLight,
        AvailableColorSchemes:
        [
            ThemeConfiguration.ColorSchemeLight,
            ThemeConfiguration.ColorSchemeDark,
            ThemeConfiguration.ColorSchemeSystem,
        ],
        IsBuiltIn: true);

    public string ResolvedCategory => Category ?? ThemeConstants.ThemeCategoryCustomer;

    public string ResolvedDefaultColorScheme =>
        DefaultColorScheme ?? ThemeConfiguration.ColorSchemeLight;

    public IReadOnlyList<string> ResolvedAvailableColorSchemes =>
        AvailableColorSchemes is { Count: > 0 }
            ? AvailableColorSchemes
            :
            [
                ThemeConfiguration.ColorSchemeLight,
                ThemeConfiguration.ColorSchemeDark,
                ThemeConfiguration.ColorSchemeSystem,
            ];
}
