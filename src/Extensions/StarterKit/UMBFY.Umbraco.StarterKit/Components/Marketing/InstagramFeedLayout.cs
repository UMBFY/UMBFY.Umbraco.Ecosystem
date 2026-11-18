namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>Instagram Feed layouts (0.100). Grid / carousel / masonry.</summary>
public static class InstagramFeedLayout
{
    public static readonly IReadOnlyList<string> Variants = ["grid", "carousel", "masonry"];

    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "slider" or "row" => "carousel",
            "pinboard" or "natural" => "masonry",
            var other => other,
        };
        return Variants.Contains(id) ? id : "grid";
    }

    public static bool UsesColumns(string variant) => variant is "grid" or "masonry";
}
