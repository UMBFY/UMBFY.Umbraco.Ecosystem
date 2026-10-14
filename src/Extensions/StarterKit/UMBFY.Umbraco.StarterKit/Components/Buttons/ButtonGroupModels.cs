using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Tracking;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

namespace UMBFY.Umbraco.StarterKit.Components.Buttons;

/// <summary>
/// Editor-authored button within a reusable button group.
/// </summary>
public sealed record UmbfyButtonInput(
    UmbfyLinkInput Link,
    ButtonStyleValue? Style = null,
    string? ColorTokenId = null,
    string? Size = null,
    string? Shape = null,
    string? Icon = null,
    string? IconPosition = null,
    TrackingSettingsValue? Tracking = null);

/// <summary>
/// Validated, render-ready button.
/// </summary>
public sealed record UmbfyButton(
    UmbfyLink Link,
    string StyleVariant,
    string? ColorTokenId,
    string Size,
    string Shape,
    string? Icon,
    string IconPosition,
    ComponentTrackingMetadata Tracking,
    string CssModifier)
{
    public bool CanRender => Link.CanRender;
}

/// <summary>
/// Collection of independently styled buttons (not Primary/Secondary hard fields).
/// </summary>
public sealed record UmbfyButtonGroup(
    IReadOnlyList<UmbfyButton> Buttons)
{
    public static UmbfyButtonGroup Empty { get; } = new([]);
}

public interface IButtonGroupResolver
{
    UmbfyButtonGroup Resolve(IEnumerable<UmbfyButtonInput>? inputs, ButtonGroupAppearance? appearance = null);
}

public sealed class ButtonGroupResolver : IButtonGroupResolver
{
    private static readonly HashSet<string> AllowedSizes = new(StringComparer.OrdinalIgnoreCase)
    {
        ButtonStylePreset.SizeSmall,
        ButtonStylePreset.SizeMedium,
        ButtonStylePreset.SizeLarge,
    };

    private static readonly HashSet<string> AllowedVariants = new(StringComparer.OrdinalIgnoreCase)
    {
        ButtonStylePreset.VariantPrimary,
        ButtonStylePreset.VariantSecondary,
        ButtonStylePreset.VariantOutline,
        ButtonStylePreset.VariantGhost,
        ButtonStylePreset.VariantText,
        "destructive",
    };

    private static readonly HashSet<string> AllowedShapes = new(StringComparer.OrdinalIgnoreCase)
    {
        "square", "rounded", "pill", "default",
    };

    private readonly IUmbfyLinkResolver _links;
    private readonly PropertyEditorValueValidator _validator;

    public ButtonGroupResolver(IUmbfyLinkResolver links, PropertyEditorValueValidator validator)
    {
        _links = links;
        _validator = validator;
    }

    public UmbfyButtonGroup Resolve(IEnumerable<UmbfyButtonInput>? inputs, ButtonGroupAppearance? appearance = null)
    {
        if (inputs is null)
        {
            return UmbfyButtonGroup.Empty;
        }

        ButtonGroupAppearance group = appearance ?? ButtonGroupAppearance.SectionDefaults;
        List<UmbfyButton> buttons = [];
        foreach (UmbfyButtonInput input in inputs)
        {
            if (buttons.Count >= group.MaxItems)
            {
                break;
            }

            UmbfyLink link = _links.Resolve(input.Link);
            if (!link.CanRender)
            {
                continue;
            }

            ButtonStyleValue style = input.Style ?? ButtonStyleValue.Primary();
            PropertyEditorValidationResult styleResult = _validator.ValidateButton(style);
            if (!styleResult.IsValid)
            {
                continue;
            }

            string variant = string.IsNullOrWhiteSpace(style.Variant)
                ? ButtonStylePreset.VariantPrimary
                : style.Variant!;
            // SK-08.12: a theme's own style renders on top of primary, so a theme without it still shows a button.
            string variantClass;
            if (AllowedVariants.Contains(variant))
            {
                variantClass = "umbfy-btn--" + variant.ToLowerInvariant();
            }
            else if (ColorSchemes.IsValidId(variant.ToLowerInvariant()))
            {
                variantClass = "umbfy-btn--primary umbfy-btn--" + variant.ToLowerInvariant();
            }
            else
            {
                variant = ButtonStylePreset.VariantPrimary;
                variantClass = "umbfy-btn--primary";
            }

            string size = string.IsNullOrWhiteSpace(input.Size)
                ? (group.DefaultSize ?? style.Size ?? ButtonStylePreset.SizeMedium)
                : input.Size!;
            if (!AllowedSizes.Contains(size))
            {
                size = ButtonStylePreset.SizeMedium;
            }

            string shape = string.IsNullOrWhiteSpace(input.Shape) ? "rounded" : SanitizeToken(input.Shape!);
            if (!AllowedShapes.Contains(shape))
            {
                shape = "rounded";
            }

            string iconPosition = string.Equals(input.IconPosition, "end", StringComparison.OrdinalIgnoreCase)
                ? "end"
                : "start";

            ComponentTrackingMetadata tracking = ComponentTrackingMetadata.FromValue(input.Tracking);
            buttons.Add(new UmbfyButton(
                Link: link,
                StyleVariant: variant.ToLowerInvariant(),
                ColorTokenId: input.ColorTokenId,
                Size: size.ToLowerInvariant(),
                Shape: shape.ToLowerInvariant(),
                Icon: string.IsNullOrWhiteSpace(input.Icon) ? null : SanitizeToken(input.Icon!),
                IconPosition: iconPosition,
                Tracking: tracking,
                CssModifier: variantClass + " umbfy-btn--shape-" + shape.ToLowerInvariant() +
                             (style.FullWidthMobile == true ? " umbfy-btn--full-mobile" : string.Empty)));
        }

        return new UmbfyButtonGroup(buttons);
    }

    private static string SanitizeToken(string value)
    {
        char[] buffer = new char[value.Length];
        int n = 0;
        foreach (char c in value.Trim())
        {
            if (char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')
            {
                buffer[n++] = c;
            }
        }

        return n == 0 ? "default" : new string(buffer, 0, n);
    }
}

public static class ButtonGroupJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static string Serialize(IReadOnlyList<UmbfyButtonInput> buttons) =>
        JsonSerializer.Serialize(buttons, Options);

    public static IReadOnlyList<UmbfyButtonInput> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Array.Empty<UmbfyButtonInput>();
        }

        UmbfyButtonInput[]? items = JsonSerializer.Deserialize<UmbfyButtonInput[]>(json, Options);
        return items ?? Array.Empty<UmbfyButtonInput>();
    }
}
