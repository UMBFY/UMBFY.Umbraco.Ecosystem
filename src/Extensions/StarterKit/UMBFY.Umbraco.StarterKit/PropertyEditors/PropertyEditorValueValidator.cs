using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.PropertyEditors;

/// <summary>
/// Server-side validation for property editor JSON values. Never trusts frontend validation alone.
/// </summary>
public sealed class PropertyEditorValueValidator
{
    private static readonly HashSet<string> SpacingPresets = new(StringComparer.OrdinalIgnoreCase)
    {
        "none", "compact", "comfortable", "spacious", "extra-spacious",
    };

    private static readonly HashSet<string> ContainerWidths = new(StringComparer.OrdinalIgnoreCase)
    {
        "narrow", "standard", "wide", "extra-wide", "full-width",
    };

    private static readonly HashSet<string> Alignments = new(StringComparer.OrdinalIgnoreCase)
    {
        "start", "center", "end", "stretch", "left", "right",
    };

    private static readonly HashSet<string> ButtonVariants = new(StringComparer.OrdinalIgnoreCase)
    {
        ButtonStylePreset.VariantPrimary,
        ButtonStylePreset.VariantSecondary,
        ButtonStylePreset.VariantOutline,
        ButtonStylePreset.VariantGhost,
        ButtonStylePreset.VariantText,
    };

    private static readonly HashSet<string> EventNamePatternAllowed = new(StringComparer.Ordinal);

    private static readonly Regex EventNameRegex = new(
        @"^[a-z][a-z0-9_]{1,63}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex ParamKeyRegex = new(
        @"^[a-z][a-z0-9_]{0,31}$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public PropertyEditorValidationResult ValidateToken(TokenStyleValue value)
    {
        List<string> errors = [];
        EnsureSchema(value.SchemaVersion, errors);
        switch (value.Mode)
        {
            case StyleValueMode.Inherit:
                break;
            case StyleValueMode.Preset:
                if (string.IsNullOrWhiteSpace(value.TokenId))
                {
                    errors.Add("Preset mode requires tokenId.");
                }
                else if (!DesignTokenIds.All.Contains(value.TokenId) &&
                         !value.TokenId.StartsWith("color.", StringComparison.Ordinal))
                {
                    errors.Add($"Unknown token id '{value.TokenId}'.");
                }

                break;
            case StyleValueMode.Custom:
                if (string.IsNullOrWhiteSpace(value.CustomValue))
                {
                    errors.Add("Custom mode requires customValue.");
                }
                else if (!CssValueValidation.IsColor(value.CustomValue) ||
                         CssValueValidation.ContainsUnsafeCss(value.CustomValue))
                {
                    errors.Add("Custom color must be a validated hex/rgba color without unsafe CSS.");
                }

                break;
            default:
                errors.Add($"Unsupported mode '{value.Mode}'.");
                break;
        }

        return Result(errors);
    }

    public PropertyEditorValidationResult ValidateSpacing(SpacingStyleValue value)
    {
        List<string> errors = [];
        EnsureSchema(value.SchemaVersion, errors);
        if (value.Mode == StyleValueMode.Preset)
        {
            if (string.IsNullOrWhiteSpace(value.Preset) || !SpacingPresets.Contains(value.Preset))
            {
                errors.Add("Spacing preset must be one of: none, compact, comfortable, spacious, extra-spacious.");
            }
        }
        else if (value.Mode == StyleValueMode.Custom && value.CustomBox is not null)
        {
            foreach (string? side in new[] { value.CustomBox.Top, value.CustomBox.Right, value.CustomBox.Bottom, value.CustomBox.Left })
            {
                if (side is null)
                {
                    continue;
                }

                if (!DesignTokenIds.All.Contains(side) && !side.StartsWith("space.", StringComparison.Ordinal))
                {
                    errors.Add($"Spacing side value '{side}' is not an approved spacing token.");
                }
            }
        }

        return Result(errors);
    }

    public PropertyEditorValidationResult ValidateTypography(TypographyStyleValue value)
    {
        List<string> errors = [];
        EnsureSchema(value.SchemaVersion, errors);
        if (value.Mode == StyleValueMode.Preset)
        {
            if (string.IsNullOrWhiteSpace(value.RoleId) ||
                (!DesignTokenIds.All.Contains(value.RoleId) && !value.RoleId.StartsWith("type.", StringComparison.Ordinal)))
            {
                errors.Add("Typography role must reference an approved type.* token.");
            }
        }

        if (value.Alignment is not null && !Alignments.Contains(value.Alignment))
        {
            errors.Add($"Unsupported text alignment '{value.Alignment}'.");
        }

        return Result(errors);
    }

    public PropertyEditorValidationResult ValidateLayout(LayoutStyleValue value)
    {
        List<string> errors = [];
        EnsureSchema(value.SchemaVersion, errors);
        if (value.Mode == StyleValueMode.Inherit)
        {
            return Result(errors);
        }

        if (value.ContainerWidth is not null && !ContainerWidths.Contains(value.ContainerWidth))
        {
            errors.Add($"Unsupported container width '{value.ContainerWidth}'.");
        }

        if (value.GridColumns is < 1 or > 12)
        {
            errors.Add("Grid columns must be between 1 and 12.");
        }

        if (value.FlexDirection is not null &&
            value.FlexDirection is not ("row" or "column" or "row-reverse" or "column-reverse"))
        {
            errors.Add($"Unsupported flex direction '{value.FlexDirection}'.");
        }

        return Result(errors);
    }

    public PropertyEditorValidationResult ValidateBackground(BackgroundStyleValue value)
    {
        List<string> errors = [];
        EnsureSchema(value.SchemaVersion, errors);
        if (value.Mode == StyleValueMode.Inherit ||
            string.Equals(value.Kind, BackgroundStyleValue.KindInherit, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value.Kind, BackgroundStyleValue.KindTransparent, StringComparison.OrdinalIgnoreCase))
        {
            return Result(errors);
        }

        if (string.Equals(value.Kind, BackgroundStyleValue.KindSemantic, StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrWhiteSpace(value.ColorTokenId))
        {
            errors.Add("Semantic background requires colorTokenId.");
        }

        if (string.Equals(value.Kind, BackgroundStyleValue.KindCustom, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(value.CustomColor) ||
                !CssValueValidation.IsColor(value.CustomColor) ||
                CssValueValidation.ContainsUnsafeCss(value.CustomColor))
            {
                errors.Add("Custom background color is invalid.");
            }
        }

        if (string.Equals(value.Kind, BackgroundStyleValue.KindMedia, StringComparison.OrdinalIgnoreCase) &&
            value.MediaKey is null)
        {
            errors.Add("Media background requires mediaKey.");
        }

        if (value.OverlayOpacity is < 0 or > 1)
        {
            errors.Add("Overlay opacity must be between 0 and 1.");
        }

        if (value.Fit is not null && value.Fit is not ("cover" or "contain"))
        {
            errors.Add("Background fit must be cover or contain.");
        }

        return Result(errors);
    }

    public PropertyEditorValidationResult ValidateButton(ButtonStyleValue value)
    {
        List<string> errors = [];
        EnsureSchema(value.SchemaVersion, errors);
        if (value.Mode == StyleValueMode.Inherit)
        {
            return Result(errors);
        }

        if (value.Variant is not null && !ButtonVariants.Contains(value.Variant))
        {
            errors.Add($"Unsupported button variant '{value.Variant}'.");
        }

        if (value.Size is not null &&
            value.Size is not (ButtonStylePreset.SizeSmall or ButtonStylePreset.SizeMedium or ButtonStylePreset.SizeLarge))
        {
            errors.Add($"Unsupported button size '{value.Size}'.");
        }

        return Result(errors);
    }

    public PropertyEditorValidationResult ValidateTracking(TrackingSettingsValue value)
    {
        List<string> errors = [];
        EnsureSchema(value.SchemaVersion, errors);
        if (!value.Enabled)
        {
            return Result(errors);
        }

        if (string.IsNullOrWhiteSpace(value.EventName) || !EventNameRegex.IsMatch(value.EventName))
        {
            errors.Add("Event name must match ^[a-z][a-z0-9_]{1,63}$.");
        }

        if (value.EventParameters is not null)
        {
            if (value.EventParameters.Count > 20)
            {
                errors.Add("At most 20 event parameters are allowed.");
            }

            HashSet<string> seen = new(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> pair in value.EventParameters)
            {
                if (!ParamKeyRegex.IsMatch(pair.Key) || !seen.Add(pair.Key))
                {
                    errors.Add($"Invalid or duplicate parameter key '{pair.Key}'.");
                }

                if (pair.Value.Length > 256 || CssValueValidation.ContainsUnsafeCss(pair.Value))
                {
                    errors.Add($"Parameter '{pair.Key}' value is invalid.");
                }
            }
        }

        if (value.InteractionId is { Length: > 128 })
        {
            errors.Add("Interaction id must be at most 128 characters.");
        }

        _ = EventNamePatternAllowed;
        return Result(errors);
    }

    public PropertyEditorValidationResult ValidateThemeSelector(ThemeSelectorValue value, IThemeRegistry registry)
    {
        List<string> errors = [];
        EnsureSchema(value.SchemaVersion, errors);
        if (value.Mode == StyleValueMode.Preset)
        {
            if (string.IsNullOrWhiteSpace(value.ThemeId) || !registry.TryGet(value.ThemeId, out _))
            {
                errors.Add($"Theme '{value.ThemeId}' is not available.");
            }
        }

        return Result(errors);
    }

    public PropertyEditorValidationResult ValidateSection(SectionAppearanceStyleValue value)
    {
        List<string> errors = [];
        EnsureSchema(value.SchemaVersion, errors);
        if (value.Background is not null)
        {
            errors.AddRange(ValidateToken(value.Background).Errors);
        }

        if (value.TextColor is not null)
        {
            errors.AddRange(ValidateToken(value.TextColor).Errors);
        }

        if (value.Layout is not null)
        {
            errors.AddRange(ValidateLayout(value.Layout).Errors);
        }

        if (value.Spacing is not null)
        {
            errors.AddRange(ValidateSpacing(value.Spacing).Errors);
        }

        return Result(errors);
    }

    private static void EnsureSchema(string schemaVersion, List<string> errors)
    {
        if (!string.Equals(schemaVersion, StarterKitSchemaVersions.PropertyEditorValue, StringComparison.Ordinal))
        {
            errors.Add($"Unsupported property editor schema '{schemaVersion}'.");
        }
    }

    private static PropertyEditorValidationResult Result(List<string> errors) =>
        errors.Count == 0
            ? PropertyEditorValidationResult.Success()
            : PropertyEditorValidationResult.Failure(errors);
}

public sealed class PropertyEditorValidationResult
{
    private PropertyEditorValidationResult(bool isValid, IReadOnlyList<string> errors)
    {
        IsValid = isValid;
        Errors = errors;
    }

    public bool IsValid { get; }

    public IReadOnlyList<string> Errors { get; }

    public static PropertyEditorValidationResult Success() => new(true, Array.Empty<string>());

    public static PropertyEditorValidationResult Failure(IReadOnlyList<string> errors) => new(false, errors);
}
