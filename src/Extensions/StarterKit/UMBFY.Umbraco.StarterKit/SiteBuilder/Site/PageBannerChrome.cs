namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Site;

/// <summary>
/// Look of the page title band a page gets when it does not open with a Hero (0.105). The band was a bare line
/// of text in a container, so a site whose breadcrumbs, buttons and sections were themed still met an unstyled
/// title on every ordinary page.
/// </summary>
public enum PageBannerStyle
{
    /// <summary>Title on the page background, as before 0.105.</summary>
    Plain,

    /// <summary>A muted band the width of the window, in the theme's quiet surface colour.</summary>
    Muted,

    /// <summary>A band in the theme's brand colour, with the inverse text colour.</summary>
    Brand,

    /// <summary>A band in the theme's dark surface, for a site whose header is dark.</summary>
    Dark,

    /// <summary>Title centred with a rule beneath it, no band.</summary>
    Centred,
}

/// <summary>Site-wide look of the page title band.</summary>
public sealed record PageBannerChrome(PageBannerStyle Style)
{
    public static PageBannerChrome Default { get; } = new(PageBannerStyle.Plain);

    /// <summary>Class on the band itself. Plain renders as it always did, with no extra class.</summary>
    public string StyleClass => Style switch
    {
        PageBannerStyle.Muted => "umbfy-page-header--muted",
        PageBannerStyle.Brand => "umbfy-page-header--brand",
        PageBannerStyle.Dark => "umbfy-page-header--dark",
        PageBannerStyle.Centred => "umbfy-page-header--centred",
        _ => string.Empty,
    };

    /// <summary>True where the band paints a dark surface, so text and breadcrumbs over it switch to the inverse colour.</summary>
    public bool IsDark => Style is PageBannerStyle.Brand or PageBannerStyle.Dark;

    public static PageBannerStyle Parse(string? stored) =>
        (stored ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "muted band" or "muted" => PageBannerStyle.Muted,
            "brand band" or "brand" => PageBannerStyle.Brand,
            "dark band" or "dark" => PageBannerStyle.Dark,
            "centred with a rule" or "centred" or "centered" => PageBannerStyle.Centred,
            _ => PageBannerStyle.Plain,
        };
}
