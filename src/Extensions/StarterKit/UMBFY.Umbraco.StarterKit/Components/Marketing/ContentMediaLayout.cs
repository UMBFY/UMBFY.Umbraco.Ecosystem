namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>How a Content + Media block lays out its copy and media.</summary>
public enum ContentMediaMode
{
    /// <summary>Copy and media side by side (stacked on phones).</summary>
    Columns,

    /// <summary>Copy and media one above the other at every width.</summary>
    Stacked,

    /// <summary>A raised copy card overlapping the media.</summary>
    Overlap,

    /// <summary>Media fills one half of the section up to the screen edge.</summary>
    SplitScreen,

    /// <summary>Media behind the whole section, copy in a card.</summary>
    Background,
}

/// <summary>
/// How each Content + Media style lays out its copy and media (0.83). One rule for the renderer and its tests.
/// </summary>
/// <remarks>
/// The heading always sits in the copy, beside or above its text. <see cref="MediaFirst"/> is also the reading order,
/// so phones (where everything stacks) show what the style shows first. Without media every style is a text section.
/// </remarks>
public sealed record ContentMediaLayout(
    string Variant,
    ContentMediaMode Mode,
    bool MediaFirst,
    bool HasMedia,
    string Sizes,
    string SectionClasses)
{
    public static readonly IReadOnlyList<string> Variants =
    [
        "image-right", "image-left", "image-top", "image-bottom", "overlapping", "contained",
        "split-screen-right", "split-screen-left", "background",
    ];

    public static ContentMediaLayout For(string? variantId, bool hasMedia)
    {
        string variant = Normalize(variantId);
        (ContentMediaMode mode, bool mediaFirst) = variant switch
        {
            "image-left" => (ContentMediaMode.Columns, true),
            "image-top" => (ContentMediaMode.Stacked, true),
            "image-bottom" => (ContentMediaMode.Stacked, false),
            "overlapping" => (ContentMediaMode.Overlap, true),
            "split-screen-right" => (ContentMediaMode.SplitScreen, false),
            "split-screen-left" => (ContentMediaMode.SplitScreen, true),
            "background" => (ContentMediaMode.Background, true),
            _ => (ContentMediaMode.Columns, false), // image-right, contained
        };

        string sizes = mode switch
        {
            ContentMediaMode.Stacked => "(min-width: 80rem) 80rem, 100vw",
            ContentMediaMode.Overlap => "(min-width: 64rem) 66vw, 100vw",
            ContentMediaMode.SplitScreen => "(min-width: 64rem) 50vw, 100vw",
            ContentMediaMode.Background => "100vw",
            _ => Rendering.ResponsiveImages.Half,
        };

        string classes = "umbfy-content-media--" + variant
            + (ModeId(mode) == variant ? string.Empty : " umbfy-content-media--" + ModeId(mode))
            + (mediaFirst ? " umbfy-content-media--media-first" : string.Empty)
            + (hasMedia ? " umbfy-content-media--has-media" : " umbfy-content-media--no-media");
        return new ContentMediaLayout(variant, mode, mediaFirst, hasMedia, sizes, classes);
    }

    /// <summary>Variant id from an id or a display name ("Split Screen — Image Left" → "split-screen-left"); unknown → image-right.</summary>
    public static string Normalize(string? variantId)
    {
        string id = string.Join('-', (variantId ?? string.Empty).Trim().ToLowerInvariant()
            .Split([' ', '-', '—', '–'], StringSplitOptions.RemoveEmptyEntries));
        id = id switch
        {
            "overlapping-media" => "overlapping",
            "contained-media" => "contained",
            "split-screen-image-right" => "split-screen-right",
            "split-screen-image-left" => "split-screen-left",
            "image-background" => "background",
            _ => id,
        };
        return Variants.Contains(id) ? id : "image-right";
    }

    private static string ModeId(ContentMediaMode mode) => mode switch
    {
        ContentMediaMode.Stacked => "stacked",
        ContentMediaMode.Overlap => "overlap",
        ContentMediaMode.SplitScreen => "split-screen",
        ContentMediaMode.Background => "background",
        _ => "columns",
    };
}
