namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>
/// How each Logo Cloud style lays out its logos, and the colour and size choices (0.89). One rule for the renderer
/// and its tests.
/// </summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class LogoCloudLayout
{
    public static readonly IReadOnlyList<string> Variants =
        ["static-grid", "inline-row", "bordered", "muted", "marquee", "cards", "split"];

    public static readonly IReadOnlyList<string> Colours = ["greyscale", "colour", "mono"];

    public static readonly IReadOnlyList<string> Sizes = ["small", "medium", "large"];

    /// <summary>Variant id from an id or a display name ("Scrolling Row" → "marquee"); unknown → static-grid.</summary>
    public static string Normalize(string? variantId)
    {
        string id = Slug(variantId);
        id = id switch
        {
            "grid" => "static-grid",
            "row" => "inline-row",
            "bordered-grid" => "bordered",
            "faded" or "faded-grid" or "muted/grayscale" => "muted",
            "scrolling-row" or "ticker" => "marquee",
            "tiles" => "cards",
            "side-by-side" => "split",
            _ => id,
        };
        return Variants.Contains(id) ? id : "static-grid";
    }

    /// <summary>Logo colour: greyscale (default; full colour on hover), colour, or mono (one colour, the text's).</summary>
    public static string Colour(string? value)
    {
        string id = Slug(value) switch
        {
            "color" or "full-colour" or "full-color" => "colour",
            "grayscale" => "greyscale",
            "one-colour" or "one-color" or "monochrome" => "mono",
            var other => other,
        };
        return Colours.Contains(id) ? id : "greyscale";
    }

    /// <summary>Logo height: small, medium (default) or large.</summary>
    public static string Size(string? value)
    {
        string id = Slug(value);
        return Sizes.Contains(id) ? id : "medium";
    }

    /// <summary>Side by Side keeps the heading, introduction and buttons in a column beside the logos.</summary>
    public static bool IntroBeside(string variant) => variant == "split";

    /// <summary>Scrolling Row repeats the logos once (hidden from assistive technology) so the loop is seamless.</summary>
    public static bool Scrolls(string variant) => variant == "marquee";

    /// <summary>Seconds per loop: about three per logo, so the speed stays the same whatever the number of logos.</summary>
    public static int LoopSeconds(int logos) => Math.Clamp(logos * 3, 12, 90);

    /// <summary>Section classes for non-default colour and size; empty for the defaults, so markup stays as before.</summary>
    public static string? SectionClasses(string colour, string size)
    {
        List<string> classes = [];
        if (colour != "greyscale")
        {
            classes.Add("umbfy-logo-cloud--" + colour);
        }

        if (size != "medium")
        {
            classes.Add("umbfy-logo-cloud--" + size);
        }

        return classes.Count == 0 ? null : string.Join(' ', classes);
    }

    private static string Slug(string? value) =>
        string.Join('-', (value ?? string.Empty).Trim().ToLowerInvariant().Split([' ', '-', '—', '–'], StringSplitOptions.RemoveEmptyEntries));
}
