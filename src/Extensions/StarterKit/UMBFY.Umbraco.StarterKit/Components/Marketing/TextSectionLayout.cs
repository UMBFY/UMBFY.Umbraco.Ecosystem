namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>How each Text Section style lays out its heading and text (0.94). One rule for the mapper, renderer and tests.</summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class TextSectionLayout
{
    public static readonly IReadOnlyList<string> Variants = ["default", "centered", "narrow", "split", "columns", "highlight"];

    /// <summary>Variant id from an id or a display name ("Heading Beside" → "split"); unknown → default.</summary>
    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "standard" => "default",
            "centred" or "center" or "centre" => "centered",
            "reading-width" or "reading" => "narrow",
            "heading-beside" or "side-by-side" => "split",
            "two-columns" => "columns",
            "highlight-box" or "callout" or "boxed" => "highlight",
            var other => other,
        };
        return Variants.Contains(id) ? id : "default";
    }

    /// <summary>Heading Beside keeps the heading and introduction in a column beside the text and buttons.</summary>
    public static bool HeadingBeside(string variant) => variant == "split";

    /// <summary>Section classes for the style: Centred also centres the text; every style gets its modifier.</summary>
    public static string Classes(string variant) =>
        "umbfy-text-section--" + variant + (variant == "centered" ? " umbfy-text-center" : string.Empty);
}
