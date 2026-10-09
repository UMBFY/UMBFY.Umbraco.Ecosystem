namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Spacing scale tokens (CSS length values).
/// </summary>
public sealed record SpacingScale(
    string Space1,
    string Space2,
    string Space3,
    string Space4,
    string Space6,
    string Space8)
{
    public static SpacingScale NeutralDefaults { get; } = new(
        Space1: "0.25rem",
        Space2: "0.5rem",
        Space3: "0.75rem",
        Space4: "1rem",
        Space6: "1.5rem",
        Space8: "2rem");

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.Space1] = Space1,
            [DesignTokenIds.Space2] = Space2,
            [DesignTokenIds.Space3] = Space3,
            [DesignTokenIds.Space4] = Space4,
            [DesignTokenIds.Space6] = Space6,
            [DesignTokenIds.Space8] = Space8,
        };
}
