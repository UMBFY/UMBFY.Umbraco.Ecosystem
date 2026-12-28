namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>How each Video style places the player (0.92). One rule for the renderer and its tests.</summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class VideoLayout
{
    public static readonly IReadOnlyList<string> Variants = ["responsive", "contained", "split", "split-reverse"];

    /// <summary>Variant id from an id or a display name ("Text Beside" → "split"); unknown → responsive.</summary>
    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "full-width" or "wide" => "responsive",
            "centred" or "centered" => "contained",
            "text-beside" or "side-by-side" or "text-first" => "split",
            "video-first" => "split-reverse",
            var other => other,
        };
        return Variants.Contains(id) ? id : "responsive";
    }

    /// <summary>Text Beside and Video First keep the heading, description and buttons in a column beside the player.</summary>
    public static bool IntroBeside(string variant) => variant is "split" or "split-reverse";
}
