using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// The look of a built-in button variant (primary, secondary, outline, ghost, text), compiled into every theme's
/// CSS as <c>.umbfy-btn--{variant}</c>. Values reference Design System token ids, never unchecked CSS. Theme-specific
/// looks are Button Styles in the Theme Designer registry (<see cref="Designer.ButtonStyleCatalog"/>).
/// </summary>
public sealed record ButtonStylePreset(
    string Id,
    string DisplayName,
    string Variant,
    string BackgroundTokenId,
    string ForegroundTokenId,
    string BorderTokenId,
    string HoverBackgroundTokenId,
    string HoverForegroundTokenId,
    string ActiveBackgroundTokenId,
    string DisabledBackgroundTokenId,
    string DisabledForegroundTokenId,
    string FocusRingTokenId,
    BorderRadiusPreset BorderRadius,
    string TypographyRoleId,
    SpacingPreset Padding,
    string IconGapTokenId,
    string Size)
{
    public const string VariantPrimary = "primary";
    public const string VariantSecondary = "secondary";
    public const string VariantOutline = "outline";
    public const string VariantGhost = "ghost";
    public const string VariantText = "text";

    /// <summary>Styled by umbfy-site.css (error colours), not compiled per theme.</summary>
    public const string VariantDestructive = "destructive";

    /// <summary>Every built-in variant an editor can pick; the one list the pickers and validators use.</summary>
    public static IReadOnlyList<string> Variants { get; } =
    [
        VariantPrimary, VariantSecondary, VariantOutline, VariantGhost, VariantText, VariantDestructive,
    ];

    public static bool IsVariant(string? value) =>
        value is not null && Variants.Contains(value, StringComparer.OrdinalIgnoreCase);

    public const string SizeSmall = "small";
    public const string SizeMedium = "medium";
    public const string SizeLarge = "large";

    public static ButtonStylePreset Primary { get; } = new(
        Id: "umbfy.button.primary",
        DisplayName: "Primary",
        Variant: VariantPrimary,
        BackgroundTokenId: DesignTokenIds.ColorButtonPrimaryBg,
        ForegroundTokenId: DesignTokenIds.ColorButtonPrimaryFg,
        BorderTokenId: DesignTokenIds.ColorButtonPrimaryBg,
        HoverBackgroundTokenId: DesignTokenIds.ColorButtonPrimaryHover,
        HoverForegroundTokenId: DesignTokenIds.ColorButtonPrimaryFg,
        ActiveBackgroundTokenId: DesignTokenIds.ColorPrimaryActive,
        DisabledBackgroundTokenId: DesignTokenIds.ColorButtonDisabledBg,
        DisabledForegroundTokenId: DesignTokenIds.ColorButtonDisabledFg,
        FocusRingTokenId: DesignTokenIds.FocusRingColor,
        BorderRadius: BorderRadiusPreset.Medium,
        TypographyRoleId: DesignTokenIds.TypeButton,
        Padding: SpacingPreset.Compact,
        IconGapTokenId: DesignTokenIds.Space2,
        Size: SizeMedium);

    public static ButtonStylePreset Secondary { get; } = Primary with
    {
        Id = "umbfy.button.secondary",
        DisplayName = "Secondary",
        Variant = VariantSecondary,
        BackgroundTokenId = DesignTokenIds.ColorButtonSecondaryBg,
        ForegroundTokenId = DesignTokenIds.ColorButtonSecondaryFg,
        BorderTokenId = DesignTokenIds.ColorButtonSecondaryBg,
        HoverBackgroundTokenId = DesignTokenIds.ColorSurfaceMuted,
        HoverForegroundTokenId = DesignTokenIds.ColorButtonSecondaryFg,
    };

    public static ButtonStylePreset Outline { get; } = Primary with
    {
        Id = "umbfy.button.outline",
        DisplayName = "Outline",
        Variant = VariantOutline,
        BackgroundTokenId = DesignTokenIds.ColorSurfacePrimary,
        ForegroundTokenId = DesignTokenIds.ColorButtonOutlineFg,
        BorderTokenId = DesignTokenIds.ColorButtonOutlineBorder,
        HoverBackgroundTokenId = DesignTokenIds.ColorSurfaceSecondary,
        HoverForegroundTokenId = DesignTokenIds.ColorButtonOutlineHover,
    };

    public static ButtonStylePreset Ghost { get; } = Primary with
    {
        Id = "umbfy.button.ghost",
        DisplayName = "Ghost",
        Variant = VariantGhost,
        BackgroundTokenId = DesignTokenIds.ColorSurfacePage,
        ForegroundTokenId = DesignTokenIds.ColorTextPrimary,
        BorderTokenId = DesignTokenIds.ColorBorderSubtle,
        HoverBackgroundTokenId = DesignTokenIds.ColorSurfaceSecondary,
        HoverForegroundTokenId = DesignTokenIds.ColorTextPrimary,
        BorderRadius = BorderRadiusPreset.Small,
    };

    public static ButtonStylePreset Text { get; } = Primary with
    {
        Id = "umbfy.button.text",
        DisplayName = "Text",
        Variant = VariantText,
        BackgroundTokenId = DesignTokenIds.ColorSurfacePage,
        ForegroundTokenId = DesignTokenIds.ColorTextLink,
        BorderTokenId = DesignTokenIds.ColorSurfacePage,
        HoverBackgroundTokenId = DesignTokenIds.ColorSurfacePage,
        HoverForegroundTokenId = DesignTokenIds.ColorTextLinkHover,
        BorderRadius = BorderRadiusPreset.None,
        Padding = SpacingPreset.None,
    };

    public static IReadOnlyList<ButtonStylePreset> NeutralDefaults { get; } =
    [
        Primary,
        Secondary,
        Outline,
        Ghost,
        Text,
    ];
}
