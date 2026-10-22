namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>The Testimonials styles (0.84), with name / unknown-style handling for stored values.</summary>
public static class TestimonialsLayout
{
    public static readonly IReadOnlyList<string> Variants =
        ["grid", "single", "highlighted", "featured-card", "carousel", "masonry", "split", "minimal"];

    /// <summary>Variant id from an id or a display name ("Wall of Quotes" → "masonry"); unknown → grid.</summary>
    public static string Normalize(string? variantId)
    {
        string id = string.Join('-', (variantId ?? string.Empty).Trim().ToLowerInvariant()
            .Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries));
        id = id switch
        {
            "single-quote" => "single",
            "highlighted-quote" => "highlighted",
            "wall-of-quotes" => "masonry",
            "photo-spotlight" => "split",
            "minimal-list" => "minimal",
            _ => id,
        };
        return Variants.Contains(id) ? id : "grid";
    }
}
