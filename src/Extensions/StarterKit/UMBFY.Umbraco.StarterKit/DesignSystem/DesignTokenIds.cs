namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Stable design token identifiers. Values are intentional public contracts.
/// </summary>
public static class DesignTokenIds
{
    public const string ColorBackground = "color.background";
    public const string ColorSurface = "color.surface";
    public const string ColorForeground = "color.foreground";
    public const string ColorMuted = "color.muted";
    public const string ColorBorder = "color.border";
    public const string ColorAccent = "color.accent";
    public const string ColorAccentForeground = "color.accent-foreground";

    public const string FontFamilySans = "font.family.sans";
    public const string FontFamilyDisplay = "font.family.display";
    public const string FontSizeBase = "font.size.base";
    public const string FontSizeLg = "font.size.lg";
    public const string FontSizeXl = "font.size.xl";
    public const string FontWeightRegular = "font.weight.regular";
    public const string FontWeightBold = "font.weight.bold";
    public const string LineHeightBase = "font.line-height.base";

    public const string Space1 = "space.1";
    public const string Space2 = "space.2";
    public const string Space3 = "space.3";
    public const string Space4 = "space.4";
    public const string Space6 = "space.6";
    public const string Space8 = "space.8";

    public const string ContainerNarrow = "container.narrow";
    public const string ContainerDefault = "container.default";
    public const string ContainerWide = "container.wide";

    public const string BreakpointSm = "breakpoint.sm";
    public const string BreakpointMd = "breakpoint.md";
    public const string BreakpointLg = "breakpoint.lg";
    public const string BreakpointXl = "breakpoint.xl";

    public static IReadOnlyList<string> All { get; } =
    [
        ColorBackground,
        ColorSurface,
        ColorForeground,
        ColorMuted,
        ColorBorder,
        ColorAccent,
        ColorAccentForeground,
        FontFamilySans,
        FontFamilyDisplay,
        FontSizeBase,
        FontSizeLg,
        FontSizeXl,
        FontWeightRegular,
        FontWeightBold,
        LineHeightBase,
        Space1,
        Space2,
        Space3,
        Space4,
        Space6,
        Space8,
        ContainerNarrow,
        ContainerDefault,
        ContainerWide,
        BreakpointSm,
        BreakpointMd,
        BreakpointLg,
        BreakpointXl,
    ];
}
