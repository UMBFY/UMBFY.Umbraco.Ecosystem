namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>How each Case Studies style lays out its projects (0.91). One rule for the renderer and its tests.</summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class CaseStudyLayout
{
    public static readonly IReadOnlyList<string> Variants = ["grid", "featured", "alternating", "compact", "overlay", "carousel"];

    /// <summary>Variant id from an id or a display name ("Text on Image" → "overlay"); unknown → grid.</summary>
    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "featured-first" => "featured",
            "alternating-rows" or "zigzag" => "alternating",
            "text-on-image" => "overlay",
            "slider" => "carousel",
            var other => other,
        };
        return Variants.Contains(id) ? id : "grid";
    }

    /// <summary>Styles whose projects sit in columns, so Grid Layout (columns per device) applies.</summary>
    public static bool UsesColumns(string variant) => variant is "grid" or "featured" or "compact" or "overlay";
}
