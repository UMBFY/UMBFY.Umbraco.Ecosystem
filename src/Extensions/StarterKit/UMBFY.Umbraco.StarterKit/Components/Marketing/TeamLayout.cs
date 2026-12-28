namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>
/// How each Team style lays out its members, the photo shapes and the member's social links (0.91). One rule for
/// the renderer and its tests.
/// </summary>
/// <remarks>The ids are stored in content, so they stay as they were; the display names say what each style is.</remarks>
public static class TeamLayout
{
    public static readonly IReadOnlyList<string> Variants = ["grid", "cards", "featured", "compact", "circle", "list", "split"];

    public static readonly IReadOnlyList<string> PhotoShapes = ["square", "portrait", "round"];

    /// <summary>Variant id from an id or a display name ("Round Photos" → "circle"); unknown → grid.</summary>
    public static string Normalize(string? variantId)
    {
        string id = LayoutIds.Slug(variantId) switch
        {
            "featured-first" => "featured",
            "round-photos" or "circle-photos" or "round" => "circle",
            "rows" or "list-rows" => "list",
            "side-by-side" => "split",
            "small-photos" or "avatars" => "compact",
            var other => other,
        };
        return Variants.Contains(id) ? id : "grid";
    }

    /// <summary>Photo shape: square (default), portrait (4:5) or round. Round Photos is always round.</summary>
    public static string PhotoShape(string? value, string variant)
    {
        if (variant == "circle")
        {
            return "round";
        }

        string id = LayoutIds.Slug(value) switch
        {
            "circle" or "circular" => "round",
            "tall" or "4:5" => "portrait",
            var other => other,
        };
        return PhotoShapes.Contains(id) ? id : "square";
    }

    /// <summary>Side by Side keeps the heading, introduction and buttons in a column beside the members.</summary>
    public static bool IntroBeside(string variant) => variant == "split";

    /// <summary>The list carries the style and (when not square) the photo shape, so the stylesheet needs no variant classes.</summary>
    public static string ListClasses(string variant, string shape) =>
        "umbfy-team__list umbfy-team__list--" + variant + (shape == "square" ? string.Empty : " umbfy-team__list--" + shape);

    /// <summary>
    /// The platform of a member's link, from its address: an id for the stylesheet and the name people know it by.
    /// Unknown sites are "website"; <c>mailto:</c> is email and <c>tel:</c> phone.
    /// </summary>
    public static (string Id, string Label) SocialPlatform(string? href)
    {
        if (string.IsNullOrWhiteSpace(href))
        {
            return ("website", "Website");
        }

        string value = href.Trim();
        if (value.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            return ("email", "Email");
        }

        if (value.StartsWith("tel:", StringComparison.OrdinalIgnoreCase))
        {
            return ("phone", "Phone");
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri))
        {
            return ("website", "Website");
        }

        string host = uri.Host.ToLowerInvariant();
        host = host.StartsWith("www.", StringComparison.Ordinal) ? host[4..] : host;
        bool Is(string domain) => host == domain || host.EndsWith("." + domain, StringComparison.Ordinal);
        return host switch
        {
            _ when Is("linkedin.com") => ("linkedin", "LinkedIn"),
            _ when Is("x.com") || Is("twitter.com") => ("x", "X"),
            _ when Is("github.com") => ("github", "GitHub"),
            _ when Is("instagram.com") => ("instagram", "Instagram"),
            _ when Is("facebook.com") => ("facebook", "Facebook"),
            _ when Is("youtube.com") || Is("youtu.be") => ("youtube", "YouTube"),
            _ when Is("bsky.app") => ("bluesky", "Bluesky"),
            _ when Is("dribbble.com") => ("dribbble", "Dribbble"),
            _ when Is("behance.net") => ("behance", "Behance"),
            _ => ("website", "Website"),
        };
    }
}

/// <summary>Style ids from display names: lower case, words joined by hyphens.</summary>
internal static class LayoutIds
{
    public static string Slug(string? value) =>
        string.Join('-', (value ?? string.Empty).Trim().ToLowerInvariant().Split([' ', '-', '—', '–'], StringSplitOptions.RemoveEmptyEntries));
}
