namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>
/// How each Page Listing style shows its pages, and the order they come in (0.91). One rule for the mapper, the
/// renderer and their tests.
/// </summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class PageListingLayout
{
    public static readonly IReadOnlyList<string> Variants = ["standard", "compact", "list", "featured", "minimal"];

    /// <summary>Sort orders. "auto" (the default) is newest first when every page has a date, else page order.</summary>
    public static readonly IReadOnlyList<string> Sorts = ["auto", "newest", "oldest", "title", "tree"];

    /// <summary>Variant id from an id or a display name ("Titles Only" → "minimal"); unknown → standard.</summary>
    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "cards" => "standard",
            "compact-cards" => "compact",
            "rows" => "list",
            "featured-first" => "featured",
            "titles-only" or "titles" => "minimal",
            var other => other,
        };
        return Variants.Contains(id) ? id : "standard";
    }

    /// <summary>Sort choice; unknown → auto.</summary>
    public static string Sort(string? value)
    {
        string id = LayoutIds.Slug(value) switch
        {
            "newest-first" or "date" => "newest",
            "oldest-first" => "oldest",
            "a-z" or "alphabetical" or "name" => "title",
            "page-order" or "tree-order" => "tree",
            var other => other,
        };
        return Sorts.Contains(id) ? id : "auto";
    }

    /// <summary>Cards and Featured First lay pages out in columns (Grid Layout applies); List and Titles Only are rows.</summary>
    public static bool UsesCards(string variant) => variant is "standard" or "compact" or "featured";

    /// <summary>Titles Only never shows images.</summary>
    public static bool ShowsImages(string variant) => variant != "minimal";

    /// <summary>
    /// Puts pages in the chosen order. <paramref name="date"/> reads a page's date (null when it has none);
    /// pages without a date sort after dated ones, keeping their page order. "auto" keeps the 0.90 behaviour.
    /// </summary>
    public static IReadOnlyList<T> Order<T>(IReadOnlyList<T> pages, string sort, Func<T, DateTime?> date, Func<T, string> title)
    {
        switch (sort)
        {
            case "newest":
                return pages.OrderBy(p => date(p) is null).ThenByDescending(p => date(p)).ToArray();
            case "oldest":
                return pages.OrderBy(p => date(p) is null).ThenBy(p => date(p)).ToArray();
            case "title":
                return pages.OrderBy(title, StringComparer.CurrentCultureIgnoreCase).ToArray();
            case "tree":
                return pages;
            default:
                return pages.Count > 1 && pages.All(p => date(p) is not null)
                    ? pages.OrderByDescending(date).ToArray()
                    : pages;
        }
    }
}
