namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Stable design token identifiers. Values are intentional public contracts.
/// SK-00 ids are preserved; SK-01 adds semantic color, typography roles, spacing,
/// layout, border/radius/shadow, motion, and responsive identifiers.
/// </summary>
public static class DesignTokenIds
{
    // --- SK-00 color ids (preserved) ---
    public const string ColorBackground = "color.background";
    public const string ColorSurface = "color.surface";
    public const string ColorForeground = "color.foreground";
    public const string ColorMuted = "color.muted";
    public const string ColorBorder = "color.border";
    public const string ColorAccent = "color.accent";
    public const string ColorAccentForeground = "color.accent-foreground";

    // --- Brand ---
    public const string ColorPrimary = "color.primary";
    public const string ColorPrimaryHover = "color.primary-hover";
    public const string ColorPrimaryActive = "color.primary-active";
    public const string ColorSecondary = "color.secondary";
    public const string ColorSecondaryHover = "color.secondary-hover";
    public const string ColorAccentHover = "color.accent-hover";

    // --- Surfaces ---
    public const string ColorSurfacePage = "color.surface.page";
    public const string ColorSurfacePrimary = "color.surface.primary";
    public const string ColorSurfaceSecondary = "color.surface.secondary";
    public const string ColorSurfaceElevated = "color.surface.elevated";
    public const string ColorSurfaceMuted = "color.surface.muted";
    public const string ColorSurfaceInverse = "color.surface.inverse";

    // --- Text ---
    public const string ColorTextPrimary = "color.text.primary";
    public const string ColorTextSecondary = "color.text.secondary";
    public const string ColorTextMuted = "color.text.muted";
    public const string ColorTextInverse = "color.text.inverse";
    public const string ColorTextHeading = "color.text.heading";
    public const string ColorTextLink = "color.text.link";
    public const string ColorTextLinkHover = "color.text.link-hover";

    // --- Borders ---
    public const string ColorBorderDefault = "color.border.default";
    public const string ColorBorderStrong = "color.border.strong";
    public const string ColorBorderSubtle = "color.border.subtle";
    public const string ColorBorderFocus = "color.border.focus";

    // --- Status ---
    public const string ColorStatusSuccess = "color.status.success";
    public const string ColorStatusWarning = "color.status.warning";
    public const string ColorStatusError = "color.status.error";
    public const string ColorStatusInfo = "color.status.info";

    // --- Buttons ---
    public const string ColorButtonPrimaryBg = "color.button.primary.bg";
    public const string ColorButtonPrimaryFg = "color.button.primary.fg";
    public const string ColorButtonPrimaryHover = "color.button.primary.hover";
    public const string ColorButtonSecondaryBg = "color.button.secondary.bg";
    public const string ColorButtonSecondaryFg = "color.button.secondary.fg";
    public const string ColorButtonOutlineBorder = "color.button.outline.border";
    public const string ColorButtonOutlineFg = "color.button.outline.fg";
    public const string ColorButtonOutlineHover = "color.button.outline.hover";
    public const string ColorButtonDisabledBg = "color.button.disabled.bg";
    public const string ColorButtonDisabledFg = "color.button.disabled.fg";

    // --- SK-00 typography ids (preserved) ---
    public const string FontFamilySans = "font.family.sans";
    public const string FontFamilyDisplay = "font.family.display";
    public const string FontSizeBase = "font.size.base";
    public const string FontSizeLg = "font.size.lg";
    public const string FontSizeXl = "font.size.xl";
    public const string FontWeightRegular = "font.weight.regular";
    public const string FontWeightBold = "font.weight.bold";
    public const string LineHeightBase = "font.line-height.base";

    // --- Font families ---
    public const string FontFamilyBody = "font.family.body";
    public const string FontFamilyHeading = "font.family.heading";
    public const string FontFamilyMono = "font.family.mono";

    // --- Typography roles ---
    public const string TypeDisplayXl = "type.display-xl";
    public const string TypeDisplayL = "type.display-l";
    public const string TypeH1 = "type.h1";
    public const string TypeH2 = "type.h2";
    public const string TypeH3 = "type.h3";
    public const string TypeH4 = "type.h4";
    public const string TypeH5 = "type.h5";
    public const string TypeH6 = "type.h6";
    public const string TypeBodyLarge = "type.body-large";
    public const string TypeBody = "type.body";
    public const string TypeBodySmall = "type.body-small";
    public const string TypeCaption = "type.caption";
    public const string TypeLabel = "type.label";
    public const string TypeButton = "type.button";

    // --- Spacing (SK-00 + SK-01) ---
    public const string Space0 = "space.0";
    public const string Space1 = "space.1";
    public const string Space2 = "space.2";
    public const string Space3 = "space.3";
    public const string Space4 = "space.4";
    public const string Space6 = "space.6";
    public const string Space8 = "space.8";
    public const string Space10 = "space.10";
    public const string Space12 = "space.12";
    public const string Space16 = "space.16";
    public const string Space20 = "space.20";
    public const string Space24 = "space.24";
    public const string Space32 = "space.32";

    // --- Containers ---
    public const string ContainerNarrow = "container.narrow";
    public const string ContainerDefault = "container.default";
    public const string ContainerStandard = "container.standard";
    public const string ContainerWide = "container.wide";
    public const string ContainerExtraWide = "container.extra-wide";
    public const string ContainerFull = "container.full";
    public const string ContainerGutter = "container.gutter";

    // --- Layout ---
    public const string LayoutGridGap = "layout.grid-gap";
    public const string LayoutColumnCount = "layout.column-count";

    // --- Breakpoints (SK-00 + semantic aliases) ---
    public const string BreakpointSm = "breakpoint.sm";
    public const string BreakpointMd = "breakpoint.md";
    public const string BreakpointLg = "breakpoint.lg";
    public const string BreakpointXl = "breakpoint.xl";
    public const string BreakpointMobile = "breakpoint.mobile";
    public const string BreakpointTablet = "breakpoint.tablet";
    public const string BreakpointDesktop = "breakpoint.desktop";
    public const string BreakpointWideDesktop = "breakpoint.wide-desktop";

    // --- Radius ---
    public const string RadiusNone = "radius.none";
    public const string RadiusSmall = "radius.small";
    public const string RadiusMedium = "radius.medium";
    public const string RadiusLarge = "radius.large";
    public const string RadiusExtraLarge = "radius.extra-large";
    public const string RadiusPill = "radius.pill";

    // --- Shadows ---
    public const string ShadowNone = "shadow.none";
    public const string ShadowSmall = "shadow.small";
    public const string ShadowMedium = "shadow.medium";
    public const string ShadowLarge = "shadow.large";
    public const string ShadowElevated = "shadow.elevated";

    // --- Motion ---
    public const string MotionDurationFast = "motion.duration.fast";
    public const string MotionDurationNormal = "motion.duration.normal";
    public const string MotionDurationSlow = "motion.duration.slow";
    public const string MotionEasingStandard = "motion.easing.standard";
    public const string MotionEasingEntrance = "motion.easing.entrance";
    public const string MotionReducedMotion = "motion.reduced-motion";

    // --- Focus / a11y ---
    public const string FocusRingColor = "focus.ring.color";
    public const string FocusRingWidth = "focus.ring.width";

    /// <summary>All built-in token ids including SK-00 and SK-01.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        ColorBackground, ColorSurface, ColorForeground, ColorMuted, ColorBorder, ColorAccent, ColorAccentForeground,
        ColorPrimary, ColorPrimaryHover, ColorPrimaryActive, ColorSecondary, ColorSecondaryHover, ColorAccentHover,
        ColorSurfacePage, ColorSurfacePrimary, ColorSurfaceSecondary, ColorSurfaceElevated, ColorSurfaceMuted, ColorSurfaceInverse,
        ColorTextPrimary, ColorTextSecondary, ColorTextMuted, ColorTextInverse, ColorTextHeading, ColorTextLink, ColorTextLinkHover,
        ColorBorderDefault, ColorBorderStrong, ColorBorderSubtle, ColorBorderFocus,
        ColorStatusSuccess, ColorStatusWarning, ColorStatusError, ColorStatusInfo,
        ColorButtonPrimaryBg, ColorButtonPrimaryFg, ColorButtonPrimaryHover,
        ColorButtonSecondaryBg, ColorButtonSecondaryFg, ColorButtonOutlineBorder,
        ColorButtonOutlineFg, ColorButtonOutlineHover, ColorButtonDisabledBg, ColorButtonDisabledFg,
        FontFamilySans, FontFamilyDisplay, FontFamilyBody, FontFamilyHeading, FontFamilyMono,
        FontSizeBase, FontSizeLg, FontSizeXl, FontWeightRegular, FontWeightBold, LineHeightBase,
        TypeDisplayXl, TypeDisplayL, TypeH1, TypeH2, TypeH3, TypeH4, TypeH5, TypeH6,
        TypeBodyLarge, TypeBody, TypeBodySmall, TypeCaption, TypeLabel, TypeButton,
        Space0, Space1, Space2, Space3, Space4, Space6, Space8, Space10, Space12, Space16, Space20, Space24, Space32,
        ContainerNarrow, ContainerDefault, ContainerStandard, ContainerWide, ContainerExtraWide, ContainerFull, ContainerGutter,
        LayoutGridGap, LayoutColumnCount,
        BreakpointSm, BreakpointMd, BreakpointLg, BreakpointXl,
        BreakpointMobile, BreakpointTablet, BreakpointDesktop, BreakpointWideDesktop,
        RadiusNone, RadiusSmall, RadiusMedium, RadiusLarge, RadiusExtraLarge, RadiusPill,
        ShadowNone, ShadowSmall, ShadowMedium, ShadowLarge, ShadowElevated,
        MotionDurationFast, MotionDurationNormal, MotionDurationSlow,
        MotionEasingStandard, MotionEasingEntrance, MotionReducedMotion,
        FocusRingColor, FocusRingWidth,
    ];

    /// <summary>SK-00 token ids only — used for backward-compat fixtures.</summary>
    public static IReadOnlyList<string> Sk00Ids { get; } =
    [
        ColorBackground, ColorSurface, ColorForeground, ColorMuted, ColorBorder, ColorAccent, ColorAccentForeground,
        FontFamilySans, FontFamilyDisplay, FontSizeBase, FontSizeLg, FontSizeXl,
        FontWeightRegular, FontWeightBold, LineHeightBase,
        Space1, Space2, Space3, Space4, Space6, Space8,
        ContainerNarrow, ContainerDefault, ContainerWide,
        BreakpointSm, BreakpointMd, BreakpointLg, BreakpointXl,
    ];
}
