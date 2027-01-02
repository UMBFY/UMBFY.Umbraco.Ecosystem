using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components.Sections;

public sealed record HeroContent(
    string Heading,
    string? Eyebrow = null,
    string? Description = null,
    string? SupportingText = null,
    string? MediaUrl = null,
    string? MediaAlt = null,
    string? VideoUrl = null,
    string? EmbedUrl = null,
    UmbfyButtonGroup? Buttons = null,
    int HeadingLevel = 2,
    string EyebrowPosition = "top",
    string EyebrowAlign = "start",
    string HeadingWeight = "m",
    string HeadingLine = "none",
    string HeadingLineWidth = "m",
    MediaSourceKind MediaKind = MediaSourceKind.None,
    bool HeadingIsParagraph = false,
    string? FormHtml = null,
    bool EmbedWaitsForConsent = false,
    (int Width, int Height)? MediaSize = null)
{
    /// <summary>
    /// Split with Form: the embedded Contact Form / Newsletter Signup, already rendered by its own mapper (trusted
    /// package markup, written as is).
    /// </summary>
    public bool HasForm => !string.IsNullOrWhiteSpace(FormHtml);

    public bool HasMedia =>
        MediaKind is MediaSourceKind.YouTube or MediaSourceKind.Vimeo
            ? !string.IsNullOrWhiteSpace(EmbedUrl)
            : !string.IsNullOrWhiteSpace(MediaUrl) || !string.IsNullOrWhiteSpace(VideoUrl) || !string.IsNullOrWhiteSpace(EmbedUrl);

    public bool HasVideo => MediaKind is MediaSourceKind.Video
        ? !string.IsNullOrWhiteSpace(VideoUrl)
        : MediaKind is MediaSourceKind.YouTube or MediaSourceKind.Vimeo
            ? !string.IsNullOrWhiteSpace(EmbedUrl)
            : !string.IsNullOrWhiteSpace(VideoUrl);

    public bool HasEmbed => MediaKind is MediaSourceKind.YouTube or MediaSourceKind.Vimeo && !string.IsNullOrWhiteSpace(EmbedUrl);
    public bool HasButtons => Buttons is { Buttons.Count: > 0 };
}

public sealed record HeroSettings(
    string VariantId,
    ComponentAppearanceSettings Appearance,
    string TextAlignment = "start",
    string MediaPosition = "end",
    bool UseOverlay = false,
    bool PrioritizeImage = true);

public sealed record HeroRenderModel(
    HeroContent Content,
    HeroSettings Settings,
    ComponentVariant Variant,
    ResolvedAppearance Appearance,
    string ThemeScopeAttribute,
    string CssClasses,
    string? StylesheetUrl,
    string? InlineStyle = null,
    string? AnchorId = null,
    UmbfyTextStyle? HeadingStyle = null,
    UmbfyTextStyle? LeadStyle = null);
