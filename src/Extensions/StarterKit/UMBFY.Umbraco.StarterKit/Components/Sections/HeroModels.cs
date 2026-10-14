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
    UmbfyButtonGroup? Buttons = null,
    int HeadingLevel = 2)
{
    public bool HasMedia => !string.IsNullOrWhiteSpace(MediaUrl) || !string.IsNullOrWhiteSpace(VideoUrl);
    public bool HasVideo => !string.IsNullOrWhiteSpace(VideoUrl);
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
