using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai.Egress;

public sealed class AiOutboundHttpGateway : IAiOutboundHttpGateway
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly AiOutboundEndpointValidator _validator;
    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;

    public AiOutboundHttpGateway(
        IHttpClientFactory httpClientFactory,
        AiOutboundEndpointValidator validator,
        IOptionsMonitor<ContentStudioAiOptions> options)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task<AiOutboundResponse> SendAsync(AiOutboundRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        AiEndpointValidationResult validation = _validator.Validate(request.RequestUri);
        if (!validation.IsValid)
            throw new AiEgressBlockedException(validation.Error ?? "The outbound request was blocked by policy.");

        ContentStudioAiOptions options = _options.CurrentValue;
        using var message = new HttpRequestMessage(request.Method, request.RequestUri);
        foreach (KeyValuePair<string, string> header in request.Headers ?? new Dictionary<string, string>())
        {
            if (IsReservedHeader(header.Key))
                throw new AiEgressBlockedException($"Header '{header.Key}' must be supplied through credential material.");
            message.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        string? secret = AttachCredential(message, request);
        if (request.JsonBody is not null)
        {
            string mediaType = "application/json";
            if (request.Headers is not null
                && request.Headers.TryGetValue("Content-Type", out string? configured)
                && !string.IsNullOrWhiteSpace(configured))
            {
                mediaType = configured.Split(';', 2, StringSplitOptions.TrimEntries)[0];
            }

            message.Content = new StringContent(request.JsonBody, Encoding.UTF8, mediaType);
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Clamp(options.RequestTimeoutSeconds, 1, 300)));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        HttpClient client = _httpClientFactory.CreateClient(ContentStudioAiConstants.EgressHttpClientName);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            using HttpResponseMessage response = await client
                .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, linked.Token)
                .ConfigureAwait(false);
            string body = await ReadBoundedAsync(response.Content, options.MaxResponseBytes, linked.Token).ConfigureAwait(false);
            return new AiOutboundResponse(
                (int)response.StatusCode,
                body,
                response.Content.Headers.ContentType?.MediaType,
                stopwatch.Elapsed);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw new AiOutboundRequestException(AiProviderErrorKind.Cancelled, "The outbound request was cancelled.");
        }
        catch (OperationCanceledException)
        {
            throw new AiOutboundRequestException(AiProviderErrorKind.Timeout, "The provider did not respond in time.");
        }
        catch (Exception ex) when (FindBlocked(ex) is AiEgressBlockedException blocked)
        {
            throw new AiEgressBlockedException(AiErrorSanitizer.Sanitize(blocked.Message, secret));
        }
        catch (HttpRequestException)
        {
            throw new AiOutboundRequestException(AiProviderErrorKind.ProviderUnavailable, "The provider endpoint could not be reached.");
        }
    }

    private static string? AttachCredential(HttpRequestMessage message, AiOutboundRequest request)
    {
        switch (request.Credential)
        {
            case null:
            case AiTrustedLocalEndpointCredential:
                return null;
            case AiBearerTokenCredential bearer:
                message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer.Value);
                message.Options.Set(AiEgressRequestOptions.CredentialHeaderNames, ["Authorization"]);
                return bearer.Value;
            case AiApiKeyCredential key:
                string header = string.IsNullOrWhiteSpace(request.ApiKeyHeaderName) ? "Authorization" : request.ApiKeyHeaderName.Trim();
                if (string.Equals(header, "Authorization", StringComparison.OrdinalIgnoreCase))
                    message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key.Value);
                else
                    message.Headers.TryAddWithoutValidation(header, key.Value);
                message.Options.Set(AiEgressRequestOptions.CredentialHeaderNames, [header]);
                return key.Value;
            default:
                throw new AiEgressBlockedException("This authentication mode is not implemented for outbound calls.");
        }
    }

    private static bool IsReservedHeader(string name) =>
        string.Equals(name, "Authorization", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Proxy-Authorization", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Cookie", StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, "Host", StringComparison.OrdinalIgnoreCase);

    private static async Task<string> ReadBoundedAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        int limit = maxBytes > 0 ? maxBytes : 2_000_000;
        if (content.Headers.ContentLength is long declared && declared > limit)
            throw new AiEgressBlockedException("The provider response exceeded the configured maximum size.");

        await using Stream stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > limit)
                throw new AiEgressBlockedException("The provider response exceeded the configured maximum size.");
            buffer.Write(chunk, 0, read);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    private static AiEgressBlockedException? FindBlocked(Exception? ex)
    {
        while (ex is not null)
        {
            if (ex is AiEgressBlockedException blocked)
                return blocked;
            ex = ex.InnerException;
        }

        return null;
    }
}
