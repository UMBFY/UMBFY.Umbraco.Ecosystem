using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAI;

internal static class OpenAiEndpointGuard
{
    public static Uri ResolveOfficialBase(AiResolvedConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        string candidate = string.IsNullOrWhiteSpace(connection.Endpoint)
            ? OpenAiProviderConstants.OfficialBaseUrl
            : connection.Endpoint.Trim();

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri))
        {
            throw new OpenAiProviderException(new AiProviderError(
                AiProviderErrorKind.Configuration,
                "The OpenAI connection endpoint must be an absolute HTTPS URL.",
                false));
        }

        EnsureOfficialHost(uri);
        // Normalise to the official base so path quirks cannot open alternate hosts.
        return new Uri(OpenAiProviderConstants.OfficialBaseUrl);
    }

    public static Uri BuildApiUri(AiResolvedConnection connection, string relativePath)
    {
        Uri baseUri = ResolveOfficialBase(connection);
        string path = relativePath.TrimStart('/');
        return new Uri(baseUri, $"{OpenAiProviderConstants.ApiVersionPrefix}/{path}");
    }

    public static void EnsureOfficialHost(Uri uri)
    {
        string host = uri.IdnHost;
        if (!string.Equals(host, OpenAiProviderConstants.OfficialHost, StringComparison.OrdinalIgnoreCase))
        {
            throw new OpenAiProviderException(new AiProviderError(
                AiProviderErrorKind.Configuration,
                $"This OpenAI provider only permits https://{OpenAiProviderConstants.OfficialHost}/. Use a separate compatible-gateway package for other hosts.",
                false));
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw new OpenAiProviderException(new AiProviderError(
                AiProviderErrorKind.Configuration,
                "OpenAI requests require HTTPS.",
                false));
        }
    }
}
