using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.Ratings;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>
/// Optional HTTPS Ecosystem client. Selected only when options.Enabled and BaseUrl is valid https.
/// Failures return <see cref="UmbfySubmissionMode.RemoteUnavailable"/> without throwing at startup.
/// </summary>
public sealed class HttpUmbfyEcosystemClient : IUmbfyEcosystemClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<HttpUmbfyEcosystemClient> _logger;

    public HttpUmbfyEcosystemClient(
        HttpClient httpClient,
        IOptions<UmbfyEcosystemOptions> options,
        ILogger<HttpUmbfyEcosystemClient> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        ArgumentNullException.ThrowIfNull(options);

        UmbfyEcosystemOptions value = options.Value;
        int timeoutSeconds = value.TimeoutSeconds <= 0 ? 15 : Math.Min(value.TimeoutSeconds, 60);
        _httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        if (!string.IsNullOrWhiteSpace(value.BaseUrl)
            && Uri.TryCreate(value.BaseUrl.Trim(), UriKind.Absolute, out Uri? baseUri)
            && baseUri.Scheme == Uri.UriSchemeHttps)
        {
            _httpClient.BaseAddress = baseUri;
        }
    }

    public Task<UmbfySubmissionResult> SubmitFeedbackAsync(
        UmbfyFeedbackSubmission submission,
        CancellationToken cancellationToken = default) =>
        PostAsync("feedback", submission, cancellationToken);

    public Task<UmbfySubmissionResult> SubmitRatingAsync(
        UmbfyPackageRating rating,
        CancellationToken cancellationToken = default) =>
        PostAsync("ratings", rating, cancellationToken);

    private async Task<UmbfySubmissionResult> PostAsync<T>(
        string relativePath,
        T payload,
        CancellationToken cancellationToken)
    {
        if (_httpClient.BaseAddress is null)
        {
            return UmbfySubmissionResult.RemoteUnavailable("Remote Ecosystem base URL is not configured.");
        }

        try
        {
            using HttpResponseMessage response = await _httpClient
                .PostAsJsonAsync(relativePath, payload, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return UmbfySubmissionResult.RemoteUnavailable(
                    $"Remote Ecosystem returned {(int)response.StatusCode}.");
            }

            string? remoteReference = null;
            try
            {
                await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
                if (document.RootElement.TryGetProperty("id", out JsonElement idElement))
                {
                    remoteReference = idElement.ToString();
                }
                else if (document.RootElement.TryGetProperty("reference", out JsonElement referenceElement))
                {
                    remoteReference = referenceElement.ToString();
                }
            }
            catch (JsonException)
            {
                // Body is optional; local persist already succeeded.
            }

            return UmbfySubmissionResult.RemoteSubmitted(remoteReference);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested && ex is OperationCanceledException)
            {
                throw;
            }

            _logger.LogWarning(ex, "UMBFY Ecosystem remote submission failed.");
            return UmbfySubmissionResult.RemoteUnavailable("Remote Ecosystem is unavailable.");
        }
    }

    public static bool IsEnabled(UmbfyEcosystemOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.Enabled)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            return false;
        }

        return Uri.TryCreate(options.BaseUrl.Trim(), UriKind.Absolute, out Uri? uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && string.IsNullOrEmpty(uri.UserInfo);
    }
}
