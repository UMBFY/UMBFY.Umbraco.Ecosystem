namespace UMBFY.Umbraco.StarterKit.Components.Sections;

/// <summary>
/// Hero Slider: the markup of each slide in order (trusted package markup, written as is) and how they change.
/// A null label uses the website's own text; autoplay is the seconds each slide shows, 0 for off.
/// </summary>
public sealed record HeroSliderRenderModel(
    IReadOnlyList<string> Slides,
    string? Label,
    string VariantId,
    string ThemeScopeAttribute,
    string CssClasses,
    int AutoplaySeconds = 0,
    string Controls = HeroSliderLayout.ArrowsAndDots,
    string? AnchorId = null,
    IReadOnlyList<HeroSliderPreview>? Previews = null);

/// <summary>What a slide's thumbnail shows: its heading, and its picture when it has one.</summary>
public sealed record HeroSliderPreview(string Title, string? ImageUrl = null);

/// <summary>The choices of a Hero Slider and their safe values.</summary>
public static class HeroSliderLayout
{
    public const string ArrowsAndDots = "arrows-dots";
    public const int MaxSlides = 6;

    /// <summary>The styles that show a thumbnail of every slide instead of dots.</summary>
    public static bool HasThumbnails(string? variantId) => variantId is "thumbnails" or "thumbnails-side";

    public static IReadOnlyList<string> ControlChoices { get; } = [ArrowsAndDots, "arrows", "dots"];

    public static string Controls(string? stored) =>
        ControlChoices.FirstOrDefault(c => string.Equals(c, stored?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? ArrowsAndDots;

    /// <summary>Seconds per slide, or 0 for off. Never faster than four seconds: text has to be readable.</summary>
    public static int Autoplay(string? stored) =>
        int.TryParse(stored?.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int seconds) && seconds > 0
            ? Math.Clamp(seconds, 4, 30)
            : 0;
}
