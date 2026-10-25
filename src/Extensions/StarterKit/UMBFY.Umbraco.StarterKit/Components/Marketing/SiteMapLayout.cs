namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>Site Map (0.102) styles and depth. One rule for the mapper, the renderer and their tests.</summary>
public static class SiteMapLayout
{
    /// <summary>tree: nested list; sections: each top-level page heads a column; inline: a row of links per level.</summary>
    public static readonly IReadOnlyList<string> Variants = ["tree", "sections", "inline"];

    public const int DefaultDepth = 3;

    /// <summary>Deepest level offered ("All levels"); the block also stops at <c>UmbfySitemapRules.MaxHtmlPages</c>.</summary>
    public const int MaxDepth = 10;

    /// <summary>Variant id from an id or a display name ("Nested List" → "tree"); unknown → tree.</summary>
    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "nested-list" or "list" or "default" => "tree",
            "sections-in-columns" or "columns" or "grid" => "sections",
            "inline-links" or "compact" => "inline",
            var other => other,
        };
        return Variants.Contains(id) ? id : "tree";
    }

    /// <summary>Levels below the start page: 1–<see cref="MaxDepth"/>, "all" for every level; unknown → 3.</summary>
    public static int Depth(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "all" => MaxDepth,
            var text when int.TryParse(text, out int depth) => Math.Clamp(depth, 1, MaxDepth),
            _ => DefaultDepth,
        };
}
