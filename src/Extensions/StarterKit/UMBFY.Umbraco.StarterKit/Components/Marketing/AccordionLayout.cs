namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>
/// How each Accordion / FAQ style lays out its items (0.86). One rule for the renderer and its tests.
/// </summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class AccordionLayout
{
    public static readonly IReadOnlyList<string> Variants =
        ["single-column", "two-column", "bordered", "minimal", "split", "numbered"];

    /// <summary>Variant id from an id or a display name ("Side by Side" → "split"); unknown → single-column.</summary>
    public static string Normalize(string? variantId)
    {
        string id = string.Join('-', (variantId ?? string.Empty).Trim().ToLowerInvariant()
            .Split([' ', '-', '—', '–'], StringSplitOptions.RemoveEmptyEntries));
        id = id switch
        {
            "list" => "single-column",
            "two-columns" => "two-column",
            "cards" => "bordered",
            "side-by-side" => "split",
            _ => id,
        };
        return Variants.Contains(id) ? id : "single-column";
    }

    /// <summary>Side by Side keeps the heading, introduction and buttons in a column beside the items.</summary>
    public static bool IntroBeside(string variant) => variant == "split";
}

/// <summary>How each Tabs style lays out its tab list (0.86).</summary>
public static class TabsLayout
{
    public static readonly IReadOnlyList<string> Variants = ["horizontal", "vertical", "pills", "boxed", "segmented"];

    /// <summary>Variant id from an id or a display name ("Underline" → "horizontal"); unknown → horizontal.</summary>
    public static string Normalize(string? variantId)
    {
        string id = string.Join('-', (variantId ?? string.Empty).Trim().ToLowerInvariant()
            .Split([' ', '-', '—', '–'], StringSplitOptions.RemoveEmptyEntries));
        id = id switch
        {
            "underline" => "horizontal",
            "side" or "side-tabs" => "vertical",
            "enclosed" => "boxed",
            "segmented-control" => "segmented",
            _ => id,
        };
        return Variants.Contains(id) ? id : "horizontal";
    }

    /// <summary>Only the side tabs run top to bottom (arrow keys Up / Down); the others run along the line.</summary>
    public static bool IsVertical(string variant) => variant == "vertical";
}
