namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>How each Icon List style lays out its items (0.93). One rule for the renderer and its tests.</summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class IconListLayout
{
    public static readonly IReadOnlyList<string> Variants = ["vertical", "two-column", "inline", "checklist", "grid", "divided", "split"];

    /// <summary>Icon Style values; "plain" (the default) is the icon on its own.</summary>
    public static readonly IReadOnlyList<string> IconStyles = ["plain", "circle", "square"];

    /// <summary>Variant id from an id or a display name ("Icon Grid" → "grid"); unknown → vertical.</summary>
    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "list" or "stacked" => "vertical",
            "two-columns" or "columns" => "two-column",
            "chips" => "inline",
            "icon-grid" => "grid",
            "divided-rows" or "rows" => "divided",
            "side-by-side" => "split",
            var other => other,
        };
        return Variants.Contains(id) ? id : "vertical";
    }

    /// <summary>Icon Style; unknown → plain. Checklist draws its own tick, Chips keep the icon small and plain.</summary>
    public static string IconStyle(string? value, string variant)
    {
        if (variant is "checklist" or "inline")
        {
            return "plain";
        }

        string id = LayoutIds.Slug(value);
        return IconStyles.Contains(id) ? id : "plain";
    }

    /// <summary>Side by Side keeps the heading, introduction and buttons in a column beside the items.</summary>
    public static bool IntroBeside(string variant) => variant == "split";

    /// <summary>Styles whose items sit in columns, so Grid Layout (columns per device) applies.</summary>
    public static bool UsesColumns(string variant) => variant is "two-column" or "grid";

    /// <summary>List classes: the style, plus the icon style when it is not plain.</summary>
    public static string ListClasses(string variant, string iconStyle) =>
        "umbfy-icon-list umbfy-icon-list--" + variant + (iconStyle == "plain" ? string.Empty : " umbfy-icon-list--icon-" + iconStyle);
}
