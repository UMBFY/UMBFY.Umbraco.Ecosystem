using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.PropertyEditors;

/// <summary>Value selection mode for styling property editors.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StyleValueMode
{
    Inherit = 0,
    Preset = 1,
    Custom = 2,
}

/// <summary>Shared JSON options for property editor documents.</summary>
public static class PropertyEditorJson
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T Deserialize<T>(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        if (json.Contains("<script", StringComparison.OrdinalIgnoreCase) ||
            json.Contains("javascript:", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Property value rejected: potentially unsafe content.");
        }

        return JsonSerializer.Deserialize<T>(json, Options)
               ?? throw new JsonException("Property value deserialized to null.");
    }
}

/// <summary>Token/preset selection common shape.</summary>
public sealed record TokenStyleValue(
    string SchemaVersion,
    StyleValueMode Mode,
    string? TokenId = null,
    string? CustomValue = null)
{
    public static TokenStyleValue Inherit() =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Inherit);

    public static TokenStyleValue Preset(string tokenId) =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Preset, TokenId: tokenId);
}

/// <summary>Spacing preset selection.</summary>
public sealed record SpacingStyleValue(
    string SchemaVersion,
    StyleValueMode Mode,
    string? Preset = null,
    SpacingBox? CustomBox = null)
{
    public static SpacingStyleValue Inherit() =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Inherit);

    public static SpacingStyleValue FromPreset(string preset) =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Preset, Preset: preset);
}

public sealed record SpacingBox(
    string? Top = null,
    string? Right = null,
    string? Bottom = null,
    string? Left = null,
    bool Linked = true);

/// <summary>
/// Typography: which HTML element a text uses (semantics) and how it looks (a theme role plus optional weight,
/// line height, tracking, family, colour and per-device roles). SK-08.12 added everything after
/// <see cref="TextTransform"/>; older values read as before.
/// </summary>
public sealed record TypographyStyleValue(
    string SchemaVersion,
    StyleValueMode Mode,
    string? RoleId = null,
    string? Alignment = null,
    string? TextTransform = null,
    string? Element = null,
    string? Weight = null,
    string? LineHeight = null,
    string? LetterSpacing = null,
    string? Family = null,
    string? ColorTokenId = null,
    TypographyResponsive? Responsive = null)
{
    public static TypographyStyleValue Inherit() =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Inherit);

    public static TypographyStyleValue FromRole(string roleId) =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Preset, RoleId: roleId);
}

/// <summary>Typography role per device (tablet 40–63.99rem, phone below 40rem); null follows the larger device.</summary>
public sealed record TypographyResponsive(string? Tablet = null, string? Mobile = null);

/// <summary>Layout configuration.</summary>
public sealed record LayoutStyleValue(
    string SchemaVersion,
    StyleValueMode Mode,
    string? ContainerWidth = null,
    string? ContentAlignment = null,
    string? TextAlignment = null,
    int? GridColumns = null,
    string? GridGapTokenId = null,
    string? FlexDirection = null,
    string? MediaPosition = null,
    string? ContentOrder = null)
{
    public static LayoutStyleValue Inherit() =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Inherit);
}

/// <summary>Background configuration.</summary>
public sealed record BackgroundStyleValue(
    string SchemaVersion,
    StyleValueMode Mode,
    string? Kind = null,
    string? ColorTokenId = null,
    string? CustomColor = null,
    Guid? MediaKey = null,
    string? Fit = null,
    string? FocalPoint = null,
    string? OverlayTokenId = null,
    double? OverlayOpacity = null,
    string? SchemeId = null,
    BackgroundGradient? Gradient = null,
    string? Position = null,
    Guid? MobileMediaKey = null,
    string? Repeat = null,
    Guid? PosterMediaKey = null)
{
    /// <summary>0.105: how an image repeats. Empty is <c>no-repeat</c>, as every image background was before.</summary>
    public static IReadOnlyList<string> Repeats { get; } = ["no-repeat", "repeat", "repeat-x", "repeat-y"];

    public const string KindScheme = "scheme";
    public const string KindGradient = "gradient";
    public const string KindInherit = "inherit";
    public const string KindTransparent = "transparent";
    public const string KindSemantic = "semantic";
    public const string KindCustom = "custom";
    public const string KindMedia = "media";

    /// <summary>
    /// 0.105: a muted, looping video behind the block (<see cref="MediaKey"/> is the video file). The optional
    /// <see cref="PosterMediaKey"/> image shows until it plays, without JavaScript and for visitors who ask for
    /// reduced motion.
    /// </summary>
    public const string KindVideo = "video";

    /// <summary>Video files a background plays; anything else is not rendered.</summary>
    public static IReadOnlyList<string> VideoExtensions { get; } = [".mp4", ".webm", ".m4v", ".ogv"];

    public static BackgroundStyleValue Inherit() =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Inherit, Kind: KindInherit);
}

/// <summary>A two-colour gradient between colour schemes (SK-08.12).</summary>
/// <param name="Type"><c>linear</c>, <c>radial</c> or (0.105) <c>conic</c>, shown as "Angular".</param>
/// <param name="From">Scheme id of the first colour.</param>
/// <param name="To">Scheme id of the second colour.</param>
/// <param name="Angle">Linear direction in degrees (0–360).</param>
public sealed record BackgroundGradient(string? Type = null, string? From = null, string? To = null, int? Angle = null);

/// <summary>Responsive override bag.</summary>
public sealed record ResponsiveStyleValue(
    string SchemaVersion,
    IReadOnlyDictionary<string, string>? Base = null,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? Responsive = null)
{
    public static ResponsiveStyleValue Empty() =>
        new(StarterKitSchemaVersions.PropertyEditorValue);
}

/// <summary>Section appearance composite.</summary>
public sealed record SectionAppearanceStyleValue(
    string SchemaVersion,
    StyleValueMode Mode,
    TokenStyleValue? Background = null,
    TokenStyleValue? TextColor = null,
    LayoutStyleValue? Layout = null,
    SpacingStyleValue? Spacing = null,
    string? Alignment = null,
    string? BorderTokenId = null,
    string? RadiusPreset = null,
    string? ShadowPreset = null,
    ResponsiveStyleValue? Responsive = null,
    string? SectionId = null,
    string? ClassPreset = null)
{
    public static SectionAppearanceStyleValue Inherit() =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Inherit);
}

/// <summary>Button style picker value.</summary>
public sealed record ButtonStyleValue(
    string SchemaVersion,
    StyleValueMode Mode,
    string? Variant = null,
    string? ColorTokenId = null,
    string? Size = null,
    string? RadiusPreset = null,
    string? IconPosition = null,
    string? IconId = null,
    bool? FullWidthMobile = null)
{
    public static ButtonStyleValue Inherit() =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Inherit);

    public static ButtonStyleValue Primary() =>
        new(
            StarterKitSchemaVersions.PropertyEditorValue,
            StyleValueMode.Preset,
            Variant: "primary",
            Size: "medium");
}

/// <summary>
/// Section style chosen for one block: the id of a style in the page theme's Sections registry (ADR-0022
/// level 3). <see cref="StyleValueMode.Inherit"/> (or an empty value) leaves the block on the theme's
/// Base Content Section.
/// </summary>
public sealed record SectionStyleValue(
    string SchemaVersion,
    StyleValueMode Mode,
    string? StyleId = null)
{
    public static SectionStyleValue Inherit() =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Inherit);

    public static SectionStyleValue Named(string styleId) =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Preset, StyleId: styleId);
}

/// <summary>Page-level theme selection (not global activation).</summary>
public sealed record ThemeSelectorValue(
    string SchemaVersion,
    StyleValueMode Mode,
    string? ThemeId = null)
{
    public static ThemeSelectorValue Inherit() =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Inherit);

    public static ThemeSelectorValue Select(string themeId) =>
        new(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Preset, ThemeId: themeId);
}

/// <summary>Interaction tracking configuration (stores config only).</summary>
public sealed record TrackingSettingsValue(
    string SchemaVersion,
    bool Enabled,
    string? EventPresetId = null,
    string? EventName = null,
    IReadOnlyDictionary<string, string>? EventParameters = null,
    string? ConsentCategory = null,
    string? TrackingPlacement = null,
    string? InteractionId = null)
{
    public static TrackingSettingsValue Disabled() =>
        new(StarterKitSchemaVersions.PropertyEditorValue, Enabled: false);
}

/// <summary>Catalog entry for a registered property editor UI.</summary>
public sealed record PropertyEditorDescriptor(
    string Alias,
    string Name,
    string Group,
    string Icon,
    string ValueSchemaId,
    string Description);
