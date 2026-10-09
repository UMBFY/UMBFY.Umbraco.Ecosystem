namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Typography tokens for the design system.
/// </summary>
public sealed record TypographyScale(
    string SansFamily,
    string DisplayFamily,
    string BaseSize,
    string LargeSize,
    string ExtraLargeSize,
    int RegularWeight,
    int BoldWeight,
    string BaseLineHeight)
{
    public static TypographyScale NeutralDefaults { get; } = new(
        SansFamily: "\"IBM Plex Sans\", \"Segoe UI\", sans-serif",
        DisplayFamily: "\"IBM Plex Sans\", \"Segoe UI\", sans-serif",
        BaseSize: "1rem",
        LargeSize: "1.25rem",
        ExtraLargeSize: "1.75rem",
        RegularWeight: 400,
        BoldWeight: 700,
        BaseLineHeight: "1.5");

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.FontFamilySans] = SansFamily,
            [DesignTokenIds.FontFamilyDisplay] = DisplayFamily,
            [DesignTokenIds.FontSizeBase] = BaseSize,
            [DesignTokenIds.FontSizeLg] = LargeSize,
            [DesignTokenIds.FontSizeXl] = ExtraLargeSize,
            [DesignTokenIds.FontWeightRegular] = RegularWeight.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [DesignTokenIds.FontWeightBold] = BoldWeight.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [DesignTokenIds.LineHeightBase] = BaseLineHeight,
        };
}
