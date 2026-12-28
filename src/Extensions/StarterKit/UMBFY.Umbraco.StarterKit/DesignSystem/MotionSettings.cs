namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Minimal motion tokens. Consumers must honor prefers-reduced-motion.
/// </summary>
public sealed record MotionSettings(
    string DurationFast,
    string DurationNormal,
    string DurationSlow,
    string EasingStandard,
    string EasingEntrance,
    string ReducedMotionDuration)
{
    public static MotionSettings NeutralDefaults { get; } = new(
        DurationFast: "150ms",
        DurationNormal: "250ms",
        DurationSlow: "400ms",
        EasingStandard: "ease",
        EasingEntrance: "ease-out",
        ReducedMotionDuration: "0.01ms");

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.MotionDurationFast] = DurationFast,
            [DesignTokenIds.MotionDurationNormal] = DurationNormal,
            [DesignTokenIds.MotionDurationSlow] = DurationSlow,
            [DesignTokenIds.MotionEasingStandard] = EasingStandard,
            [DesignTokenIds.MotionEasingEntrance] = EasingEntrance,
            [DesignTokenIds.MotionReducedMotion] = ReducedMotionDuration,
        };
}
