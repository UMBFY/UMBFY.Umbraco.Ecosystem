using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Aggregate design token document with explicit schema versioning.
/// SK-01 adds optional Radii/Shadows/Motion/Layout/DarkColors/ResponsiveOverrides;
/// omitted sections resolve to neutral defaults (SK-00 JSON remains compatible).
/// </summary>
public sealed record DesignTokens(
    string SchemaVersion,
    ColorPalette Colors,
    TypographyScale Typography,
    SpacingScale Spacing,
    ContainerSettings Containers,
    BreakpointSettings Breakpoints,
    IReadOnlyDictionary<string, string> Extensions,
    BorderRadiusScale? Radii = null,
    ShadowScale? Shadows = null,
    MotionSettings? Motion = null,
    LayoutSettings? Layout = null,
    ColorPalette? DarkColors = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? ResponsiveOverrides = null,
    string? FocusRingColor = null,
    string? FocusRingWidth = null)
{
    public static DesignTokens CreateNeutralDefaults() =>
        new(
            SchemaVersion: StarterKitSchemaVersions.DesignTokens,
            Colors: ColorPalette.NeutralDefaults,
            Typography: TypographyScale.NeutralDefaults,
            Spacing: SpacingScale.NeutralDefaults,
            Containers: ContainerSettings.NeutralDefaults,
            Breakpoints: BreakpointSettings.NeutralDefaults,
            Extensions: new Dictionary<string, string>(StringComparer.Ordinal),
            Radii: BorderRadiusScale.NeutralDefaults,
            Shadows: ShadowScale.NeutralDefaults,
            Motion: MotionSettings.NeutralDefaults,
            Layout: LayoutSettings.NeutralDefaults,
            DarkColors: ColorPalette.NeutralDarkDefaults,
            ResponsiveOverrides: CreateDefaultResponsiveOverrides(),
            FocusRingColor: ColorPalette.NeutralDefaults.ResolvedBorders.Focus,
            FocusRingWidth: "2px");

    public BorderRadiusScale ResolvedRadii => Radii ?? BorderRadiusScale.NeutralDefaults;

    public ShadowScale ResolvedShadows => Shadows ?? ShadowScale.NeutralDefaults;

    public MotionSettings ResolvedMotion => Motion ?? MotionSettings.NeutralDefaults;

    public LayoutSettings ResolvedLayout => Layout ?? LayoutSettings.NeutralDefaults;

    public ColorPalette ResolvedDarkColors => DarkColors ?? ColorPalette.NeutralDarkDefaults;

    public string ResolvedFocusRingColor => FocusRingColor ?? Colors.ResolvedBorders.Focus;

    public string ResolvedFocusRingWidth => FocusRingWidth ?? "2px";

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> ResolvedResponsiveOverrides =>
        ResponsiveOverrides ?? CreateDefaultResponsiveOverrides();

    /// <summary>
    /// Flattens known tokens plus extension tokens into a single id→value map (light/default mode).
    /// Extension keys must not collide with known token ids.
    /// </summary>
    public IReadOnlyDictionary<string, string> ToFlatTokenMap()
    {
        Dictionary<string, string> map = new(StringComparer.Ordinal);

        foreach (KeyValuePair<string, string> pair in Colors.ToTokenMap()
                     .Concat(Typography.ToTokenMap())
                     .Concat(Spacing.ToTokenMap())
                     .Concat(Containers.ToTokenMap())
                     .Concat(Breakpoints.ToTokenMap())
                     .Concat(ResolvedRadii.ToTokenMap())
                     .Concat(ResolvedShadows.ToTokenMap())
                     .Concat(ResolvedMotion.ToTokenMap())
                     .Concat(ResolvedLayout.ToTokenMap()))
        {
            map[pair.Key] = pair.Value;
        }

        map[DesignTokenIds.FocusRingColor] = ResolvedFocusRingColor;
        map[DesignTokenIds.FocusRingWidth] = ResolvedFocusRingWidth;

        foreach (KeyValuePair<string, string> extension in Extensions)
        {
            map[extension.Key] = extension.Value;
        }

        return map;
    }

    public IReadOnlyDictionary<string, string> ToFlatDarkTokenMap()
    {
        Dictionary<string, string> map = new(ToFlatTokenMap(), StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in ResolvedDarkColors.ToTokenMap())
        {
            map[pair.Key] = pair.Value;
        }

        map[DesignTokenIds.FocusRingColor] = ResolvedDarkColors.ResolvedBorders.Focus;
        return map;
    }

    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> CreateDefaultResponsiveOverrides() =>
        new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            [DesignTokenIds.BreakpointDesktop] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DesignTokenIds.ContainerGutter] = "1.5rem",
                [DesignTokenIds.LayoutGridGap] = "2rem",
            },
            [DesignTokenIds.BreakpointWideDesktop] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DesignTokenIds.ContainerGutter] = "2rem",
            },
        };
}
