namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>How each Process style lays out its steps (0.91). One rule for the renderer and its tests.</summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class ProcessLayout
{
    public static readonly IReadOnlyList<string> Variants = ["numbered", "horizontal", "vertical", "cards", "icons", "alternating", "split"];

    /// <summary>Variant id from an id or a display name ("Steps in a Row" → "horizontal"); unknown → numbered.</summary>
    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "numbered-list" or "list" => "numbered",
            "steps-in-a-row" or "row" => "horizontal",
            "timeline" => "vertical",
            "zigzag" or "zigzag-timeline" => "alternating",
            "side-by-side" => "split",
            var other => other,
        };
        return Variants.Contains(id) ? id : "numbered";
    }

    /// <summary>Side by Side keeps the heading, introduction and buttons in a column beside the steps.</summary>
    public static bool IntroBeside(string variant) => variant == "split";

    /// <summary>Styles whose steps sit in columns, so Grid Layout (columns per device) applies.</summary>
    public static bool UsesColumns(string variant) => variant is "horizontal" or "cards" or "icons";
}
