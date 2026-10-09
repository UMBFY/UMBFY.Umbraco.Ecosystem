namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Semantic color tokens. Values are CSS color strings (hex recommended).
/// </summary>
public sealed record ColorPalette(
    string Background,
    string Surface,
    string Foreground,
    string Muted,
    string Border,
    string Accent,
    string AccentForeground)
{
    public static ColorPalette NeutralDefaults { get; } = new(
        Background: "#F7F7F5",
        Surface: "#FFFFFF",
        Foreground: "#1A1A1A",
        Muted: "#6B6B6B",
        Border: "#D9D9D4",
        Accent: "#2F5D50",
        AccentForeground: "#FFFFFF");

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.ColorBackground] = Background,
            [DesignTokenIds.ColorSurface] = Surface,
            [DesignTokenIds.ColorForeground] = Foreground,
            [DesignTokenIds.ColorMuted] = Muted,
            [DesignTokenIds.ColorBorder] = Border,
            [DesignTokenIds.ColorAccent] = Accent,
            [DesignTokenIds.ColorAccentForeground] = AccentForeground,
        };
}
