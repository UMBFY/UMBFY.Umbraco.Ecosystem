namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Layout container max-width tokens.
/// </summary>
public sealed record ContainerSettings(
    string Narrow,
    string Default,
    string Wide)
{
    public static ContainerSettings NeutralDefaults { get; } = new(
        Narrow: "40rem",
        Default: "64rem",
        Wide: "80rem");

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.ContainerNarrow] = Narrow,
            [DesignTokenIds.ContainerDefault] = Default,
            [DesignTokenIds.ContainerWide] = Wide,
        };
}
