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

    /// <summary>The shape class of a button whose shape is left to its style and the theme (no rule of its own).</summary>
    internal const string ThemeShape = "theme";

    private static readonly HashSet<string> AllowedShapes = new(StringComparer.OrdinalIgnoreCase)
    {
        "square", "rounded", "pill", "default", ThemeShape,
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

            // An empty Style is "Theme default": the theme's Base Button (ButtonStyleCatalog.DefaultId).
            ButtonStyleValue style = input.Style ?? ButtonStyleValue.Inherit();
            PropertyEditorValidationResult styleResult = _validator.ValidateButton(style);
            if (!styleResult.IsValid)
            {
                continue;
            }

            bool themeDefault = IsThemeDefault(style);
            string variant = themeDefault ? ButtonStylePreset.VariantPrimary : style.Variant!;
            // SK-08.12: a theme's own style renders on top of primary, so a theme without it still shows a button.
            string variantClass;
            if (themeDefault)
            {
                // "Theme default" is the Base Button the theme designer edits. A theme that never edited it has no
                // rule for that class, so the button looks exactly as Primary did before.
                variantClass = "umbfy-btn--primary umbfy-btn--" + StyleRegistry.ButtonDefaultId;
            }
            else if (ButtonStylePreset.IsVariant(variant))
            {
                variantClass = "umbfy-btn--" + variant.ToLowerInvariant();
            }
            else if (StyleRegistry.IsButtonId(variant) || ColorSchemes.IsValidId(variant.ToLowerInvariant()))
            {
                variantClass = "umbfy-btn--primary umbfy-btn--" + variant.ToLowerInvariant();
            }
            else
            {
                variant = ButtonStylePreset.VariantPrimary;
                variantClass = "umbfy-btn--primary";
            }

            // A size or shape the editor chose for this button (or the block chose for its buttons) wins over the
            // button's style; left empty, the style and then the theme decide (umbfy-btn--sized, shape-*).
            string? chosenSize = string.IsNullOrWhiteSpace(input.Size) ? group.DefaultSize : input.Size;
            string size = chosenSize ?? style.Size ?? ButtonStylePreset.SizeMedium;
            if (!AllowedSizes.Contains(size))
            {
                size = ButtonStylePreset.SizeMedium;
                chosenSize = null;
            }

            string shape = string.IsNullOrWhiteSpace(input.Shape) ? ThemeShape : SanitizeToken(input.Shape!);
            if (!AllowedShapes.Contains(shape) || shape == "default")
            {
                shape = ThemeShape;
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
                             (chosenSize is not null && AllowedSizes.Contains(chosenSize) ? " umbfy-btn--sized" : string.Empty) +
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

    /// <summary>
    /// Whether a stored button style is "Theme default" (the theme's Base Button). That is no look at all, or the
    /// shape starter sites and older content were saved in: <c>{"variant":"primary"}</c> with no mode, which the
    /// picker has always shown as Theme default. Any other look is the editor's own choice, mode or not, so a
    /// seeded Secondary or Outline button keeps its look. The picker reads a value the same way
    /// (<c>button-style-picker.element.ts</c>), so what the editor sees selected is what the page draws.
    /// </summary>
    internal static bool IsThemeDefault(ButtonStyleValue style) =>
        string.IsNullOrWhiteSpace(style.Variant) ||
        (style.Mode == StyleValueMode.Inherit &&
         string.Equals(style.Variant, ButtonStylePreset.VariantPrimary, StringComparison.OrdinalIgnoreCase));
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
