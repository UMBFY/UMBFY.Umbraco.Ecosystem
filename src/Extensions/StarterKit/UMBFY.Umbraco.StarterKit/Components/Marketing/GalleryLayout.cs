namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>How each Gallery style lays out its images (0.92). One rule for the renderer and its tests.</summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class GalleryLayout
{
    public static readonly IReadOnlyList<string> Variants = ["grid", "masonry", "featured", "carousel", "mosaic"];

    /// <summary>Image Shape values (the shared "UMBFY - Aspect Ratio" picker). "auto" keeps the style's own shape.</summary>
    public static readonly IReadOnlyList<string> Shapes = ["auto", "16-9", "21-9", "3-2", "4-3", "1-1", "3-4"];

    /// <summary>Variant id from an id or a display name ("Featured First" → "featured"); unknown → grid.</summary>
    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "masonry-like" or "natural" or "natural-heights" => "masonry",
            "featured-image" or "featured-first" => "featured",
            "slider" => "carousel",
            "tiles" => "mosaic",
            var other => other,
        };
        return Variants.Contains(id) ? id : "grid";
    }

    /// <summary>
    /// CSS aspect ratio for a shape ("16-9" → "16 / 9"); null for auto, unknown values and the styles whose tiles
    /// have their own shape (Masonry keeps each image's shape, Mosaic fills its tiles).
    /// </summary>
    public static string? Ratio(string variant, string? shape)
    {
        if (variant is "masonry" or "mosaic")
        {
            return null;
        }

        string? id = shape?.Trim().ToLowerInvariant();
        return id is not null && id != "auto" && Shapes.Contains(id) ? id.Replace("-", " / ", StringComparison.Ordinal) : null;
    }

    /// <summary>
    /// Styles that follow Grid Layout's columns per device. Mosaic keeps its own four columns (two on phones) so its
    /// groups tile exactly; Carousel is one row.
    /// </summary>
    public static bool UsesColumns(string variant) => variant is "grid" or "featured" or "masonry";

    /// <summary>Mosaic groups: one large tile and four small ones.</summary>
    public const int MosaicGroup = 5;

    /// <summary>The image shown larger: the first in Featured First, the first of each Mosaic group.</summary>
    public static bool IsLead(string variant, int index) =>
        variant == "featured" ? index == 0 : variant == "mosaic" && index % MosaicGroup == 0;
}
