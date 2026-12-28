using System.Globalization;
using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Validates design token documents for supported values and stable identifiers.
/// Accepts SK-00 schema version; SK-01 fields are additive with defaults when omitted.
/// </summary>
public sealed class DesignTokenValidator
{
    private static readonly HashSet<string> AllowedAlignments = new(StringComparer.OrdinalIgnoreCase)
    {
        "start", "center", "end", "stretch", "left", "right",
    };

    private static readonly HashSet<string> AllowedFlexDirections = new(StringComparer.OrdinalIgnoreCase)
    {
        "row", "column", "row-reverse", "column-reverse",
    };

    public DesignTokenValidationResult Validate(DesignTokens tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        List<string> errors = [];

        if (!string.Equals(tokens.SchemaVersion, StarterKitSchemaVersions.DesignTokens, StringComparison.Ordinal))
        {
            errors.Add($"Unsupported design token schema version '{tokens.SchemaVersion}'.");
        }

        ValidateColors(tokens.Colors, "colors", errors);
        ValidateColors(tokens.ResolvedDarkColors, "darkColors", errors);
        ValidateTypography(tokens.Typography, errors);
        ValidateSpacing(tokens.Spacing, errors);
        ValidateContainers(tokens.Containers, errors);
        ValidateBreakpoints(tokens.Breakpoints, errors);
        ValidateRadii(tokens.ResolvedRadii, errors);
        ValidateShadows(tokens.ResolvedShadows, errors);
        ValidateMotion(tokens.ResolvedMotion, errors);
        ValidateLayout(tokens.ResolvedLayout, errors);

        if (!CssValueValidation.IsColor(tokens.ResolvedFocusRingColor))
        {
            errors.Add($"{DesignTokenIds.FocusRingColor} must be a valid CSS color.");
        }

        if (!CssValueValidation.IsCssLength(tokens.ResolvedFocusRingWidth))
        {
            errors.Add($"{DesignTokenIds.FocusRingWidth} must be a CSS length.");
        }

        IReadOnlyDictionary<string, string> flat = tokens.ToFlatTokenMap();
        foreach (KeyValuePair<string, IReadOnlyDictionary<string, string>> breakpoint in tokens.ResolvedResponsiveOverrides)
        {
            if (!flat.ContainsKey(breakpoint.Key) &&
                !DesignTokenIds.All.Contains(breakpoint.Key, StringComparer.Ordinal))
            {
                errors.Add($"Responsive override breakpoint '{breakpoint.Key}' is not a known breakpoint token.");
            }

            foreach (KeyValuePair<string, string> overridePair in breakpoint.Value)
            {
                if (string.IsNullOrWhiteSpace(overridePair.Key))
                {
                    errors.Add("Responsive override token ids must not be empty.");
                    continue;
                }

                if (CssValueValidation.IsTokenReference(overridePair.Value))
                {
                    string? refId = CssValueValidation.TryGetTokenReferenceId(overridePair.Value);
                    if (refId is null || !flat.ContainsKey(refId))
                    {
                        errors.Add($"Responsive override '{overridePair.Key}' references unknown token '{refId}'.");
                    }
                }
                else if (!CssValueValidation.IsCssLength(overridePair.Value) &&
                         !CssValueValidation.IsColor(overridePair.Value) &&
                         !CssValueValidation.IsFontSize(overridePair.Value))
                {
                    errors.Add($"Responsive override '{overridePair.Key}' has an unsupported value.");
                }
            }
        }

        foreach (KeyValuePair<string, string> extension in tokens.Extensions)
        {
            if (string.IsNullOrWhiteSpace(extension.Key))
            {
                errors.Add("Extension token ids must not be empty.");
                continue;
            }

            if (DesignTokenIds.All.Contains(extension.Key, StringComparer.Ordinal))
            {
                errors.Add($"Extension token id '{extension.Key}' collides with a built-in token id.");
            }

            if (string.IsNullOrWhiteSpace(extension.Value))
            {
                errors.Add($"Extension token '{extension.Key}' must not be empty.");
            }
        }

        _ = TokenReferenceResolver.Resolve(flat, out IReadOnlyList<string> refErrors);
        errors.AddRange(refErrors);

        return errors.Count == 0
            ? DesignTokenValidationResult.Success()
            : DesignTokenValidationResult.Failure(errors);
    }

    private static void ValidateColors(ColorPalette colors, string prefix, List<string> errors)
    {
        ValidateColor(colors.Background, $"{prefix}.{DesignTokenIds.ColorBackground}", errors);
        ValidateColor(colors.Surface, $"{prefix}.{DesignTokenIds.ColorSurface}", errors);
        ValidateColor(colors.Foreground, $"{prefix}.{DesignTokenIds.ColorForeground}", errors);
        ValidateColor(colors.Muted, $"{prefix}.{DesignTokenIds.ColorMuted}", errors);
        ValidateColor(colors.Border, $"{prefix}.{DesignTokenIds.ColorBorder}", errors);
        ValidateColor(colors.Accent, $"{prefix}.{DesignTokenIds.ColorAccent}", errors);
        ValidateColor(colors.AccentForeground, $"{prefix}.{DesignTokenIds.ColorAccentForeground}", errors);

        BrandColorTokens brand = colors.ResolvedBrand;
        ValidateColor(brand.Primary, $"{prefix}.{DesignTokenIds.ColorPrimary}", errors);
        ValidateColor(brand.PrimaryHover, $"{prefix}.{DesignTokenIds.ColorPrimaryHover}", errors);
        ValidateColor(brand.PrimaryActive, $"{prefix}.{DesignTokenIds.ColorPrimaryActive}", errors);
        ValidateColor(brand.Secondary, $"{prefix}.{DesignTokenIds.ColorSecondary}", errors);
        ValidateColor(brand.SecondaryHover, $"{prefix}.{DesignTokenIds.ColorSecondaryHover}", errors);
        ValidateColor(brand.AccentHover, $"{prefix}.{DesignTokenIds.ColorAccentHover}", errors);

        SurfaceColorTokens surfaces = colors.ResolvedSurfaces;
        ValidateColor(surfaces.Page, $"{prefix}.{DesignTokenIds.ColorSurfacePage}", errors);
        ValidateColor(surfaces.Primary, $"{prefix}.{DesignTokenIds.ColorSurfacePrimary}", errors);
        ValidateColor(surfaces.Secondary, $"{prefix}.{DesignTokenIds.ColorSurfaceSecondary}", errors);
        ValidateColor(surfaces.Elevated, $"{prefix}.{DesignTokenIds.ColorSurfaceElevated}", errors);
        ValidateColor(surfaces.Muted, $"{prefix}.{DesignTokenIds.ColorSurfaceMuted}", errors);
        ValidateColor(surfaces.Inverse, $"{prefix}.{DesignTokenIds.ColorSurfaceInverse}", errors);

        TextColorTokens text = colors.ResolvedText;
        ValidateColor(text.Primary, $"{prefix}.{DesignTokenIds.ColorTextPrimary}", errors);
        ValidateColor(text.Secondary, $"{prefix}.{DesignTokenIds.ColorTextSecondary}", errors);
        ValidateColor(text.Muted, $"{prefix}.{DesignTokenIds.ColorTextMuted}", errors);
        ValidateColor(text.Inverse, $"{prefix}.{DesignTokenIds.ColorTextInverse}", errors);
        ValidateColor(text.ResolvedHeading, $"{prefix}.{DesignTokenIds.ColorTextHeading}", errors);
        ValidateColor(text.Link, $"{prefix}.{DesignTokenIds.ColorTextLink}", errors);
        ValidateColor(text.LinkHover, $"{prefix}.{DesignTokenIds.ColorTextLinkHover}", errors);

        BorderColorTokens borders = colors.ResolvedBorders;
        ValidateColor(borders.Default, $"{prefix}.{DesignTokenIds.ColorBorderDefault}", errors);
        ValidateColor(borders.Strong, $"{prefix}.{DesignTokenIds.ColorBorderStrong}", errors);
        ValidateColor(borders.Subtle, $"{prefix}.{DesignTokenIds.ColorBorderSubtle}", errors);
        ValidateColor(borders.Focus, $"{prefix}.{DesignTokenIds.ColorBorderFocus}", errors);

        StatusColorTokens status = colors.ResolvedStatus;
        ValidateColor(status.Success, $"{prefix}.{DesignTokenIds.ColorStatusSuccess}", errors);
        ValidateColor(status.Warning, $"{prefix}.{DesignTokenIds.ColorStatusWarning}", errors);
        ValidateColor(status.Error, $"{prefix}.{DesignTokenIds.ColorStatusError}", errors);
        ValidateColor(status.Info, $"{prefix}.{DesignTokenIds.ColorStatusInfo}", errors);

        ButtonColorTokens buttons = colors.ResolvedButtons;
        ValidateColor(buttons.PrimaryBackground, $"{prefix}.{DesignTokenIds.ColorButtonPrimaryBg}", errors);
        ValidateColor(buttons.PrimaryForeground, $"{prefix}.{DesignTokenIds.ColorButtonPrimaryFg}", errors);
        ValidateColor(buttons.PrimaryHover, $"{prefix}.{DesignTokenIds.ColorButtonPrimaryHover}", errors);
        ValidateColor(buttons.SecondaryBackground, $"{prefix}.{DesignTokenIds.ColorButtonSecondaryBg}", errors);
        ValidateColor(buttons.SecondaryForeground, $"{prefix}.{DesignTokenIds.ColorButtonSecondaryFg}", errors);
        ValidateColor(buttons.OutlineBorder, $"{prefix}.{DesignTokenIds.ColorButtonOutlineBorder}", errors);
        ValidateColor(buttons.OutlineForeground ?? colors.ResolvedText.Link, $"{prefix}.{DesignTokenIds.ColorButtonOutlineFg}", errors);
        ValidateColor(buttons.OutlineHover ?? colors.ResolvedText.LinkHover, $"{prefix}.{DesignTokenIds.ColorButtonOutlineHover}", errors);
        ValidateColor(buttons.DisabledBackground, $"{prefix}.{DesignTokenIds.ColorButtonDisabledBg}", errors);
        ValidateColor(buttons.DisabledForeground, $"{prefix}.{DesignTokenIds.ColorButtonDisabledFg}", errors);
    }

    private static void ValidateTypography(TypographyScale typography, List<string> errors)
    {
        if (!CssValueValidation.IsFontStack(typography.SansFamily))
        {
            errors.Add($"{DesignTokenIds.FontFamilySans} must be a safe font stack.");
        }

        if (!CssValueValidation.IsFontStack(typography.DisplayFamily))
        {
            errors.Add($"{DesignTokenIds.FontFamilyDisplay} must be a safe font stack.");
        }

        if (!CssValueValidation.IsFontStack(typography.ResolvedBodyFamily))
        {
            errors.Add($"{DesignTokenIds.FontFamilyBody} must be a safe font stack.");
        }

        if (!CssValueValidation.IsFontStack(typography.ResolvedHeadingFamily))
        {
            errors.Add($"{DesignTokenIds.FontFamilyHeading} must be a safe font stack.");
        }

        if (!CssValueValidation.IsFontStack(typography.ResolvedMonoFamily))
        {
            errors.Add($"{DesignTokenIds.FontFamilyMono} must be a safe font stack.");
        }

        ValidateFontSize(typography.BaseSize, DesignTokenIds.FontSizeBase, errors);
        ValidateFontSize(typography.LargeSize, DesignTokenIds.FontSizeLg, errors);
        ValidateFontSize(typography.ExtraLargeSize, DesignTokenIds.FontSizeXl, errors);

        if (typography.RegularWeight is < 100 or > 900)
        {
            errors.Add($"{DesignTokenIds.FontWeightRegular} must be between 100 and 900.");
        }

        if (typography.BoldWeight is < 100 or > 900)
        {
            errors.Add($"{DesignTokenIds.FontWeightBold} must be between 100 and 900.");
        }

        foreach ((string roleId, TypographyRole role) in typography.ResolvedRoles)
        {
            ValidateFontSize(role.FontSize, $"{roleId}.size", errors);
            if (role.FontWeight is < 100 or > 900)
            {
                errors.Add($"{roleId}.weight must be between 100 and 900.");
            }
        }
    }

    private static void ValidateSpacing(SpacingScale spacing, List<string> errors)
    {
        ValidateCssLength(spacing.ResolvedSpace0, DesignTokenIds.Space0, errors);
        ValidateCssLength(spacing.Space1, DesignTokenIds.Space1, errors);
        ValidateCssLength(spacing.Space2, DesignTokenIds.Space2, errors);
        ValidateCssLength(spacing.Space3, DesignTokenIds.Space3, errors);
        ValidateCssLength(spacing.Space4, DesignTokenIds.Space4, errors);
        ValidateCssLength(spacing.Space6, DesignTokenIds.Space6, errors);
        ValidateCssLength(spacing.Space8, DesignTokenIds.Space8, errors);
        ValidateCssLength(spacing.ResolvedSpace10, DesignTokenIds.Space10, errors);
        ValidateCssLength(spacing.ResolvedSpace12, DesignTokenIds.Space12, errors);
        ValidateCssLength(spacing.ResolvedSpace16, DesignTokenIds.Space16, errors);
        ValidateCssLength(spacing.ResolvedSpace20, DesignTokenIds.Space20, errors);
        ValidateCssLength(spacing.ResolvedSpace24, DesignTokenIds.Space24, errors);
        ValidateCssLength(spacing.ResolvedSpace32, DesignTokenIds.Space32, errors);
    }

    private static void ValidateContainers(ContainerSettings containers, List<string> errors)
    {
        ValidateCssLength(containers.Narrow, DesignTokenIds.ContainerNarrow, errors);
        ValidateCssLength(containers.Default, DesignTokenIds.ContainerDefault, errors);
        ValidateCssLength(containers.Wide, DesignTokenIds.ContainerWide, errors);
        ValidateCssLength(containers.ResolvedStandard, DesignTokenIds.ContainerStandard, errors);
        ValidateCssLength(containers.ResolvedExtraWide, DesignTokenIds.ContainerExtraWide, errors);
        ValidateCssLength(containers.ResolvedFull, DesignTokenIds.ContainerFull, errors);
        ValidateCssLength(containers.ResolvedGutter, DesignTokenIds.ContainerGutter, errors);
    }

    private static void ValidateBreakpoints(BreakpointSettings breakpoints, List<string> errors)
    {
        ValidateCssLength(breakpoints.Small, DesignTokenIds.BreakpointSm, errors);
        ValidateCssLength(breakpoints.Medium, DesignTokenIds.BreakpointMd, errors);
        ValidateCssLength(breakpoints.Large, DesignTokenIds.BreakpointLg, errors);
        ValidateCssLength(breakpoints.ExtraLarge, DesignTokenIds.BreakpointXl, errors);
        ValidateCssLength(breakpoints.ResolvedMobile, DesignTokenIds.BreakpointMobile, errors);
        ValidateCssLength(breakpoints.ResolvedTablet, DesignTokenIds.BreakpointTablet, errors);
        ValidateCssLength(breakpoints.ResolvedDesktop, DesignTokenIds.BreakpointDesktop, errors);
        ValidateCssLength(breakpoints.ResolvedWideDesktop, DesignTokenIds.BreakpointWideDesktop, errors);

        double[] ordered =
        [
            ParseLength(breakpoints.ResolvedTablet),
            ParseLength(breakpoints.ResolvedDesktop),
            ParseLength(breakpoints.ResolvedWideDesktop),
        ];

        if (ordered[0] > ordered[1] || ordered[1] > ordered[2])
        {
            errors.Add("Breakpoints must be ascending: tablet ≤ desktop ≤ wide-desktop.");
        }
    }

    private static void ValidateRadii(BorderRadiusScale radii, List<string> errors)
    {
        ValidateCssLength(radii.None, DesignTokenIds.RadiusNone, errors);
        ValidateCssLength(radii.Small, DesignTokenIds.RadiusSmall, errors);
        ValidateCssLength(radii.Medium, DesignTokenIds.RadiusMedium, errors);
        ValidateCssLength(radii.Large, DesignTokenIds.RadiusLarge, errors);
        ValidateCssLength(radii.ExtraLarge, DesignTokenIds.RadiusExtraLarge, errors);
        ValidateCssLength(radii.Pill, DesignTokenIds.RadiusPill, errors);
    }

    private static void ValidateShadows(ShadowScale shadows, List<string> errors)
    {
        ValidateShadow(shadows.None, DesignTokenIds.ShadowNone, errors);
        ValidateShadow(shadows.Small, DesignTokenIds.ShadowSmall, errors);
        ValidateShadow(shadows.Medium, DesignTokenIds.ShadowMedium, errors);
        ValidateShadow(shadows.Large, DesignTokenIds.ShadowLarge, errors);
        ValidateShadow(shadows.Elevated, DesignTokenIds.ShadowElevated, errors);
    }

    private static void ValidateMotion(MotionSettings motion, List<string> errors)
    {
        if (!CssValueValidation.IsCssTime(motion.DurationFast))
        {
            errors.Add($"{DesignTokenIds.MotionDurationFast} must be a CSS time.");
        }

        if (!CssValueValidation.IsCssTime(motion.DurationNormal))
        {
            errors.Add($"{DesignTokenIds.MotionDurationNormal} must be a CSS time.");
        }

        if (!CssValueValidation.IsCssTime(motion.DurationSlow))
        {
            errors.Add($"{DesignTokenIds.MotionDurationSlow} must be a CSS time.");
        }

        if (!CssValueValidation.IsCssEasing(motion.EasingStandard))
        {
            errors.Add($"{DesignTokenIds.MotionEasingStandard} must be a supported easing function.");
        }

        if (!CssValueValidation.IsCssEasing(motion.EasingEntrance))
        {
            errors.Add($"{DesignTokenIds.MotionEasingEntrance} must be a supported easing function.");
        }

        if (!CssValueValidation.IsCssTime(motion.ReducedMotionDuration))
        {
            errors.Add($"{DesignTokenIds.MotionReducedMotion} must be a CSS time.");
        }
    }

    private static void ValidateLayout(LayoutSettings layout, List<string> errors)
    {
        ValidateCssLength(layout.GridGap, DesignTokenIds.LayoutGridGap, errors);
        if (layout.ColumnCount is < 1 or > 24)
        {
            errors.Add($"{DesignTokenIds.LayoutColumnCount} must be between 1 and 24.");
        }

        if (!AllowedAlignments.Contains(layout.ContentAlignment))
        {
            errors.Add("layout.content-alignment has an unsupported value.");
        }

        if (!AllowedAlignments.Contains(layout.SectionAlignment))
        {
            errors.Add("layout.section-alignment has an unsupported value.");
        }

        if (!AllowedFlexDirections.Contains(layout.FlexDirection))
        {
            errors.Add("layout.flex-direction has an unsupported value.");
        }
    }

    private static void ValidateColor(string value, string tokenId, List<string> errors)
    {
        if (!CssValueValidation.IsColor(value))
        {
            errors.Add($"{tokenId} must be a #RGB/#RRGGBB/#RRGGBBAA hex, rgba(), transparent, or currentColor.");
        }
    }

    private static void ValidateCssLength(string value, string tokenId, List<string> errors)
    {
        if (!CssValueValidation.IsCssLength(value))
        {
            errors.Add($"{tokenId} must be a CSS length (px, rem, em, %, or 0).");
        }
    }

    private static void ValidateFontSize(string value, string tokenId, List<string> errors)
    {
        if (!CssValueValidation.IsFontSize(value))
        {
            errors.Add($"{tokenId} must be a CSS length or clamp() expression.");
        }
    }

    private static void ValidateShadow(string value, string tokenId, List<string> errors)
    {
        if (!CssValueValidation.IsBoxShadow(value))
        {
            errors.Add($"{tokenId} must be 'none' or a validated box-shadow expression.");
        }
    }

    private static double ParseLength(string value)
    {
        if (string.Equals(value, "0", StringComparison.Ordinal))
        {
            return 0;
        }

        if (value.EndsWith("rem", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(value[..^3], NumberStyles.Float, CultureInfo.InvariantCulture, out double rem))
        {
            return rem;
        }

        if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(value[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out double px))
        {
            return px / 16d;
        }

        return 0;
    }
}

/// <summary>
/// Result of design token validation.
/// </summary>
public sealed class DesignTokenValidationResult
{
    private DesignTokenValidationResult(bool isValid, IReadOnlyList<string> errors)
    {
        IsValid = isValid;
        Errors = errors;
    }

    public bool IsValid { get; }

    public IReadOnlyList<string> Errors { get; }

    public string FailureMessage =>
        Errors.Count == 0
            ? string.Empty
            : string.Join(CultureInfo.InvariantCulture.TextInfo.ListSeparator + " ", Errors);

    public static DesignTokenValidationResult Success() => new(true, Array.Empty<string>());

    public static DesignTokenValidationResult Failure(IReadOnlyList<string> errors) =>
        new(false, errors);
}
