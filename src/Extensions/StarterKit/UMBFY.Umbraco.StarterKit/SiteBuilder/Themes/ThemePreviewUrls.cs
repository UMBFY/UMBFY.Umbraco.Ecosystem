namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;

/// <summary>Helpers so Theme Designer preview iframes stay on the backoffice host.</summary>
public static class ThemePreviewUrls
{
    /// <summary>Keeps only path + query from Absolute or relative page URLs.</summary>
    public static string SameOriginPath(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url == "#")
        {
            return string.Empty;
        }

        if (Uri.TryCreate(url, UriKind.Absolute, out Uri? absolute))
        {
            return absolute.PathAndQuery;
        }

        return url.StartsWith('/') ? url : "/" + url;
    }
}
