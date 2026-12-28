namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>
/// How each CTA Banner style lays out its copy, actions and image (0.81). One rule for the renderer and its tests.
/// </summary>
/// <remarks>
/// Centered and Split show the image as content (with its alt text). Full Background uses it as a decorative backdrop
/// under an overlay. Horizontal and Compact are one-row strips, so the image is kept in the field but not shown.
/// Split without an image falls back to the Centered layout.
/// </remarks>
public sealed record CtaBannerLayout(
    string Variant,
    string Align,
    string ButtonAlign,
    bool MediaColumn,
    bool Backdrop,
    string Sizes,
    string SectionClasses)
{
    public static CtaBannerLayout For(string? variantId, string? mediaUrl, string? sectionAlign)
    {
        string variant = Normalize(variantId);
        bool hasMedia = !string.IsNullOrWhiteSpace(mediaUrl);
        bool strip = variant is "horizontal" or "compact";
        bool split = variant == "split" && hasMedia;
        bool backdrop = variant == "full-background" && hasMedia;

        string align = sectionAlign ?? (strip || split ? "start" : "center");

        // In a strip the actions sit at the end of the row; when the row wraps on phones they follow the copy.
        string buttonAlign = strip ? "start" : align;

        bool mediaColumn = hasMedia && (variant == "centered" || split);
        // The layout class follows the resolved style (also when the setting holds a display name).
        List<string> classes = ["umbfy-cta-banner--" + variant, mediaColumn || backdrop ? "umbfy-cta-banner--has-media" : "umbfy-cta-banner--no-media"];
        if (backdrop)
        {
            classes.Add("umbfy-cta-banner--backdrop");
            classes.Add("umbfy-on-dark");
        }

        return new CtaBannerLayout(
            variant,
            align,
            buttonAlign,
            MediaColumn: mediaColumn,
            Backdrop: backdrop,
            Sizes: split ? Rendering.ResponsiveImages.Half : "(min-width: 56rem) 56rem, 100vw",
            SectionClasses: string.Join(' ', classes));
    }

    /// <summary>Variant id from an id or a display name ("Full Background" → "full-background"); unknown → centered.</summary>
    public static string Normalize(string? variantId)
    {
        string id = (variantId ?? string.Empty).Trim().ToLowerInvariant().Replace(' ', '-');
        return id is "horizontal" or "split" or "full-background" or "compact" ? id : "centered";
    }
}
