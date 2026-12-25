using System.Net.Http.Headers;
using System.Text;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAI;

/// <summary>
/// Thin HTTP helper bound to the Content Studio AiEgress named client. Never builds a private HttpClient.
/// </summary>
internal sealed class OpenAiHttpTransport
{
    private readonly IHttpClientFactory? _httpClientFactory;
    private readonly HttpMessageHandler? _handler;

    public OpenAiHttpTransport(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
    }

    /// <summary>Test-only constructor that still applies no private sockets when the handler is a fake.</summary>
    internal OpenAiHttpTransport(HttpMessageHandler handler)
    {
        _handler = handler ?? throw new ArgumentNullException(nameof(handler));
    }

    public async Task<OpenAiHttpResult> SendAsync(
        AiResolvedConnection connection,
        HttpMethod method,
        Uri requestUri,
        string? jsonBody,
        CancellationToken cancellationToken,
        bool image = false)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(requestUri);
        OpenAiEndpointGuard.EnsureOfficialHost(requestUri);

        using HttpRequestMessage message = new(method, requestUri);
        ApplyCredential(message, connection);
        ApplyOptionalHeaders(message, connection);
        if (jsonBody is not null)
            message.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        int maxBytes = image ? AiImageResponse.MaxResponseBytes : OpenAiProviderConstants.MaxResponseBytes;
        if (image)
            message.Options.Set(AiImageResponse.IsImageCall, true);

        using HttpClient client = CreateClient();
        using HttpResponseMessage response = await client
            .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        long? contentLength = response.Content.Headers.ContentLength;
        if (contentLength > maxBytes)
        {
            throw new OpenAiProviderException(new AiProviderError(
                AiProviderErrorKind.Protocol,
                "The OpenAI response exceeded the maximum allowed size.",
                false));
        }

        string body = await ReadBodyBoundedAsync(response, maxBytes, cancellationToken).ConfigureAwait(false);
        return new OpenAiHttpResult(response.StatusCode, body, response.Headers.RetryAfter?.Delta);
    }

    private static async Task<string> ReadBodyBoundedAsync(HttpResponseMessage response, int maxBytes, CancellationToken cancellationToken)
    {
        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var limited = new MemoryStream(capacity: 64 * 1024);
        var buffer = new byte[16 * 1024];
        int total = 0;
        while (true)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            if (read == 0)
                break;
            total += read;
            if (total > maxBytes)
            {
                throw new OpenAiProviderException(new AiProviderError(
                    AiProviderErrorKind.Protocol,
                    "The OpenAI response exceeded the maximum allowed size.",
                    false));
            }

            await limited.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        limited.Position = 0;
        using var reader = new StreamReader(limited, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
    }

    private HttpClient CreateClient()
    {
        if (_handler is not null)
            return new HttpClient(_handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };

        HttpClient client = _httpClientFactory!.CreateClient(OpenAiProviderConstants.EgressHttpClientName);
        client.Timeout = Timeout.InfiniteTimeSpan; // caller / egress options own the timeout
        return client;
    }

    private static void ApplyCredential(HttpRequestMessage message, AiResolvedConnection connection)
    {
        string? secret = connection.CredentialMaterial switch
        {
            AiApiKeyCredential key => key.Value,
            AiBearerTokenCredential bearer => bearer.Value,
            _ => connection.Credential,
        };

        if (string.IsNullOrWhiteSpace(secret))
            throw new OpenAiProviderException(
                new AiProviderError(AiProviderErrorKind.Configuration, "No OpenAI API key is available on the resolved connection.", false));

        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
    }

    private static void ApplyOptionalHeaders(HttpRequestMessage message, AiResolvedConnection connection)
    {
        if (connection.Settings.TryGetValue(OpenAiProviderConstants.OrganizationFieldId, out string? org)
            && !string.IsNullOrWhiteSpace(org))
        {
            message.Headers.TryAddWithoutValidation("OpenAI-Organization", org.Trim());
        }

        if (connection.Settings.TryGetValue(OpenAiProviderConstants.ProjectFieldId, out string? project)
            && !string.IsNullOrWhiteSpace(project))
        {
            message.Headers.TryAddWithoutValidation("OpenAI-Project", project.Trim());
        }
    }
}

internal sealed record OpenAiHttpResult(System.Net.HttpStatusCode StatusCode, string Body, TimeSpan? RetryAfter);

internal sealed class OpenAiProviderException : AiProviderException
{
    public OpenAiProviderException(AiProviderError error)
        : base(error)
    {
    }
}
