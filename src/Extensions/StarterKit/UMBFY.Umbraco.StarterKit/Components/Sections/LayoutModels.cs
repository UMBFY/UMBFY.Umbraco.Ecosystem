using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components.Sections;

public sealed record SectionContainerSettings(
    string? AnchorId,
    ComponentAppearanceSettings Appearance,
    string VerticalAlign = "start",
    bool ShowBorder = false)
{
    public static SectionContainerSettings CreateDefault() =>
        new(null, ComponentAppearanceSettings.TextSectionDefaults);
}

public sealed record SectionContainerRenderModel(
    SectionContainerSettings Settings,
    ResolvedAppearance Appearance,
    string CssClasses,
    string ThemeScopeAttribute,
    string? InnerHtml);

public enum ColumnLayoutPreset
{
    One = 1,
    TwoEqual = 2,
    ThirtySeventy = 3,
    SeventyThirty = 4,
    ThreeEqual = 5,
    FourEqual = 6,
}

public sealed record ColumnsSettings(
    ColumnLayoutPreset Layout,
    string Gap = "medium",
    string VerticalAlign = "start",
    string MobileStackOrder = "normal",
    ComponentAppearanceSettings? Appearance = null)
{
    public static ColumnsSettings TwoEqual() =>
        new(ColumnLayoutPreset.TwoEqual);
}

public sealed record ColumnsRenderModel(
    ColumnsSettings Settings,
    IReadOnlyList<string> ColumnHtml,
    string CssClasses,
    string ThemeScopeAttribute,
    string GridTemplate);
