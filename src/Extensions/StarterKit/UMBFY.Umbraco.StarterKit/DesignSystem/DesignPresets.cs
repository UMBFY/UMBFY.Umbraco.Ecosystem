namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Programmatic design presets (not commercial themes). Corporate themes belong to SK-09.
/// </summary>
public static class DesignPresets
{
    public const string NeutralLightId = "umbfy.preset.neutral-light";
    public const string NeutralDarkId = "umbfy.preset.neutral-dark";
    public const string CompactSpacingId = "umbfy.preset.spacing.compact";
    public const string ComfortableSpacingId = "umbfy.preset.spacing.comfortable";
    public const string SpaciousSpacingId = "umbfy.preset.spacing.spacious";

    public static DesignTokens NeutralLight() => DesignTokens.CreateNeutralDefaults();

    public static DesignTokens NeutralDark() =>
        DesignTokens.CreateNeutralDefaults() with
        {
            Colors = ColorPalette.NeutralDarkDefaults,
            DarkColors = ColorPalette.NeutralDarkDefaults,
            FocusRingColor = ColorPalette.NeutralDarkDefaults.ResolvedBorders.Focus,
        };

    public static DesignTokens WithSpacingPreset(DesignTokens tokens, SpacingPreset preset)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        // Spacing presets adjust section-oriented defaults via extension metadata + layout gap.
        string gap = SpacingPresetMap.Resolve(tokens.Spacing, preset);
        return tokens with
        {
            Layout = tokens.ResolvedLayout with { GridGap = gap },
            Extensions = new Dictionary<string, string>(tokens.Extensions, StringComparer.Ordinal)
            {
                ["preset.spacing"] = preset.ToString(),
            },
        };
    }

    public static DesignTokens CompactSpacing(DesignTokens? basis = null) =>
        WithSpacingPreset(basis ?? NeutralLight(), SpacingPreset.Compact);

    public static DesignTokens ComfortableSpacing(DesignTokens? basis = null) =>
        WithSpacingPreset(basis ?? NeutralLight(), SpacingPreset.Comfortable);

    public static DesignTokens SpaciousSpacing(DesignTokens? basis = null) =>
        WithSpacingPreset(basis ?? NeutralLight(), SpacingPreset.Spacious);

    public static DesignTokens Resolve(string presetId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(presetId);
        return presetId switch
        {
            NeutralLightId => NeutralLight(),
            NeutralDarkId => NeutralDark(),
            CompactSpacingId => CompactSpacing(),
            ComfortableSpacingId => ComfortableSpacing(),
            SpaciousSpacingId => SpaciousSpacing(),
            _ => throw new KeyNotFoundException($"Unknown design preset '{presetId}'."),
        };
    }

    public static IReadOnlyList<string> AllIds { get; } =
    [
        NeutralLightId,
        NeutralDarkId,
        CompactSpacingId,
        ComfortableSpacingId,
        SpaciousSpacingId,
    ];
}
