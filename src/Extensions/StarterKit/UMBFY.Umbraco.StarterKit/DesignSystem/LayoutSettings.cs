using System.Globalization;

namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Layout configuration (grid/flex foundations). Not tied to a CSS framework.
/// </summary>
public sealed record LayoutSettings(
    string GridGap,
    int ColumnCount,
    string ContentAlignment,
    string SectionAlignment,
    string FlexDirection)
{
    public static LayoutSettings NeutralDefaults { get; } = new(
        GridGap: "1.5rem",
        ColumnCount: 12,
        ContentAlignment: "start",
        SectionAlignment: "stretch",
        FlexDirection: "column");

    public IReadOnlyDictionary<string, string> ToTokenMap() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DesignTokenIds.LayoutGridGap] = GridGap,
            [DesignTokenIds.LayoutColumnCount] = ColumnCount.ToString(CultureInfo.InvariantCulture),
            ["layout.content-alignment"] = ContentAlignment,
            ["layout.section-alignment"] = SectionAlignment,
            ["layout.flex-direction"] = FlexDirection,
        };
}
