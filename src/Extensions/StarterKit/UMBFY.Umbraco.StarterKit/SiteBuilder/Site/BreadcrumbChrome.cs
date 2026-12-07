namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Site;

/// <summary>Where the breadcrumb trail is rendered (SK-08.14).</summary>
public enum BreadcrumbPlacement
{
    AfterHeader,
    InBanner,
    AfterBanner,
    BeforeFooter,
}

/// <summary>Visual style of the breadcrumb trail (SK-08.14).</summary>
public enum BreadcrumbStyle
{
    Simple,
    Pills,
    Underline,
}

/// <summary>Site-wide breadcrumb chrome: placement and look.</summary>
public sealed record BreadcrumbChrome(BreadcrumbPlacement Placement, BreadcrumbStyle Style)
{
    public static BreadcrumbChrome Default { get; } = new(BreadcrumbPlacement.AfterHeader, BreadcrumbStyle.Simple);

    public string StyleClass => Style switch
    {
        BreadcrumbStyle.Pills => "umbfy-breadcrumbs--pills",
        BreadcrumbStyle.Underline => "umbfy-breadcrumbs--underline",
        _ => "umbfy-breadcrumbs--simple",
    };

    public static BreadcrumbPlacement ParsePlacement(string? stored) =>
        (stored ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "in banner (over hero)" or "in-banner" or "banner" => BreadcrumbPlacement.InBanner,
            "after banner" or "after-banner" => BreadcrumbPlacement.AfterBanner,
            "before footer" or "before-footer" => BreadcrumbPlacement.BeforeFooter,
            _ => BreadcrumbPlacement.AfterHeader,
        };

    public static BreadcrumbStyle ParseStyle(string? stored) =>
        (stored ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "pills" => BreadcrumbStyle.Pills,
            "underline" => BreadcrumbStyle.Underline,
            _ => BreadcrumbStyle.Simple,
        };
}
