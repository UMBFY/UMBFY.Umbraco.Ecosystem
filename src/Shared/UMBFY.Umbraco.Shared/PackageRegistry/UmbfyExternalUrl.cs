namespace UMBFY.Umbraco.Shared.PackageRegistry;

/// <summary>Validates optional external documentation/support URLs for Hub display.</summary>
public static class UmbfyExternalUrl
{
    public static string? NormalizeOrNull(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri? uri))
        {
            return null;
        }

        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
        {
            return null;
        }

        // Block credentials and non-network hosts that could be used for SSRF-style abuse later.
        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        return uri.AbsoluteUri;
    }
}
