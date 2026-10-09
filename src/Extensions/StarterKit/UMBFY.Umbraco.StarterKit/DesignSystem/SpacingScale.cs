namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Spacing scale tokens (CSS length values). Positions map to centralized rem values.
/// SK-00 properties Space1–Space8 are preserved; SK-01 adds 0, 10, 12, 16, 20, 24, 32.
/// </summary>
public sealed record SpacingScale(
    string Space1,
    string Space2,
    string Space3,
    string Space4,
    string Space6,
    string Space8,
    string? Space0 = null,
    string? Space10 = null,
    string? Space12 = null,
    string? Space16 = null,
    string? Space20 = null,
    string? Space24 = null,
    string? Space32 = null)
{
    /// <summary>Canonical rem map for scale positions (documented contract).</summary>
    public static IReadOnlyDictionary<int, string> CanonicalRemMap { get; } =
        new Dictionary<int, string>
        {
            [0] = "0",
            [1] = "0.25rem",
            [2] = "0.5rem",
            [3] = "0.75rem",
            [4] = "1rem",
            [6] = "1.5rem",
            [8] = "2rem",
            [10] = "2.5rem",
            [12] = "3rem",
            [16] = "4rem",
            [20] = "5rem",
            [24] = "6rem",
            [32] = "8rem",
        };

    public static SpacingScale NeutralDefaults { get; } = FromCanonical();

    public string ResolvedSpace0 => Space0 ?? CanonicalRemMap[0];
    public string ResolvedSpace10 => Space10 ?? CanonicalRemMap[10];
    public string ResolvedSpace12 => Space12 ?? CanonicalRemMap[12];
    public string ResolvedSpace16 => Space16 ?? CanonicalRemMap[16];
    public string ResolvedSpace20 => Space20 ?? CanonicalRemMap[20];
    public string ResolvedSpace24 => Space24 ?? CanonicalRemMap[24];
    public string ResolvedSpace32 => Space32 ?? CanonicalRemMap[32];

    public static SpacingScale FromCanonical() =>
        new(
            Space1: CanonicalRemMap[1],
            Space2: CanonicalRemMap[2],
            Space3: CanonicalRemMap[3],
            Space4: CanonicalRemMap[4],
            Space6: CanonicalRemMap[6],
            Space8: CanonicalRemMap[8],
            Space0: CanonicalRemMap[0],
            Space10: CanonicalRemMap[10],
            Space12: CanonicalRemMap[12],
            Space16: CanonicalRemMap[16],
            Space20: CanonicalRemMap[20],
            Space24: CanonicalRemMap[24],
            Space32: CanonicalRemMap[32]);

    public string ResolveStep(int step) =>
        step switch
        {
            0 => ResolvedSpace0,
            1 => Space1,
            2 => Space2,
            3 => Space3,
            4 => Space4,
            6 => Space6,
            8 => Space8,
            10 => ResolvedSpace10,
            12 => ResolvedSpace12,
            16 => ResolvedSpace16,
            20 => ResolvedSpace20,
            24 => ResolvedSpace24,
            32 => ResolvedSpace32,
            _ => throw new ArgumentOutOfRangeException(nameof(step), step, "Unknown spacing scale step."),
        };

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.Space0] = ResolvedSpace0,
            [DesignTokenIds.Space1] = Space1,
            [DesignTokenIds.Space2] = Space2,
            [DesignTokenIds.Space3] = Space3,
            [DesignTokenIds.Space4] = Space4,
            [DesignTokenIds.Space6] = Space6,
            [DesignTokenIds.Space8] = Space8,
            [DesignTokenIds.Space10] = ResolvedSpace10,
            [DesignTokenIds.Space12] = ResolvedSpace12,
            [DesignTokenIds.Space16] = ResolvedSpace16,
            [DesignTokenIds.Space20] = ResolvedSpace20,
            [DesignTokenIds.Space24] = ResolvedSpace24,
            [DesignTokenIds.Space32] = ResolvedSpace32,
        };
}

/// <summary>
/// Named spacing presets for editors (section/component padding).
/// </summary>
public enum SpacingPreset
{
    None = 0,
    Compact = 1,
    Comfortable = 2,
    Spacious = 3,
    ExtraSpacious = 4,
}

/// <summary>
/// Maps spacing presets to scale steps.
/// </summary>
public static class SpacingPresetMap
{
    public static int ToScaleStep(SpacingPreset preset) =>
        preset switch
        {
            SpacingPreset.None => 0,
            SpacingPreset.Compact => 4,
            SpacingPreset.Comfortable => 6,
            SpacingPreset.Spacious => 8,
            SpacingPreset.ExtraSpacious => 12,
            _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, null),
        };

    public static string Resolve(SpacingScale scale, SpacingPreset preset) =>
        scale.ResolveStep(ToScaleStep(preset));
}
