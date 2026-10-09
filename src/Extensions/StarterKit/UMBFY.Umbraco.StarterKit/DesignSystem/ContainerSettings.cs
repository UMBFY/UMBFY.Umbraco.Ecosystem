namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Layout container max-width tokens. SK-00 Narrow/Default/Wide preserved;
/// SK-01 adds Standard alias, ExtraWide, Full, and gutter.
/// </summary>
public sealed record ContainerSettings(
    string Narrow,
    string Default,
    string Wide,
    string? Standard = null,
    string? ExtraWide = null,
    string? Full = null,
    string? HorizontalPadding = null)
{
    public static ContainerSettings NeutralDefaults { get; } = new(
        Narrow: "40rem",
        Default: "64rem",
        Wide: "80rem",
        Standard: "64rem",
        ExtraWide: "90rem",
        Full: "100%",
        HorizontalPadding: "1rem");

    public string ResolvedStandard => Standard ?? Default;

    public string ResolvedExtraWide => ExtraWide ?? "90rem";

    public string ResolvedFull => Full ?? "100%";

    public string ResolvedGutter => HorizontalPadding ?? "1rem";

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.ContainerNarrow] = Narrow,
            [DesignTokenIds.ContainerDefault] = Default,
            [DesignTokenIds.ContainerStandard] = ResolvedStandard,
            [DesignTokenIds.ContainerWide] = Wide,
            [DesignTokenIds.ContainerExtraWide] = ResolvedExtraWide,
            [DesignTokenIds.ContainerFull] = ResolvedFull,
            [DesignTokenIds.ContainerGutter] = ResolvedGutter,
        };
}

/// <summary>
/// Named container width presets.
/// </summary>
public enum ContainerWidthPreset
{
    Narrow = 0,
    Standard = 1,
    Wide = 2,
    ExtraWide = 3,
    FullWidth = 4,
}
