using UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Options accessor for CDN base URL and public path joining.
/// </summary>
public sealed class AssetPipelineOptionsAccessor
{
    private readonly Microsoft.Extensions.Options.IOptions<Core.StarterKitOptions> _options;

    public AssetPipelineOptionsAccessor(Microsoft.Extensions.Options.IOptions<Core.StarterKitOptions> options)
    {
        _options = options;
    }

    /// <summary>See <see cref="Core.StarterKitOptions.AllowThemeScripts"/>.</summary>
    public bool AllowThemeScripts => _options.Value.AllowThemeScripts;

    public string ResolvePublicUrl(string relativePath)
    {
        string normalized = AssetPathValidation.NormalizeRelativePath(relativePath);
        string localPath = "/assets/umbfy/" + normalized;

        string? baseUrl = _options.Value.AssetPublicBaseUrl;
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return localPath;
        }

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? baseUri) ||
            (baseUri.Scheme != Uri.UriSchemeHttps && baseUri.Scheme != Uri.UriSchemeHttp))
        {
            throw new InvalidOperationException("AssetPublicBaseUrl must be an absolute http(s) URL.");
        }

        if (!string.IsNullOrEmpty(baseUri.UserInfo))
        {
            throw new InvalidOperationException("AssetPublicBaseUrl must not include credentials.");
        }

        Uri combined = new(baseUri, "assets/umbfy/" + normalized);
        if (!string.Equals(combined.Host, baseUri.Host, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("CDN URL resolution rejected untrusted host.");
        }

        return combined.AbsoluteUri;
    }
}
