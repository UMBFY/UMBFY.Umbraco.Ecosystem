using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.Ratings;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>
/// HTTPS Ecosystem client. Selected only when options.Enabled and BaseUrl is valid https.
/// Failures classify permanent 4xx vs transient 408/429/5xx; bounded retries happen in the outbox.
/// </summary>
public sealed partial class HttpUmbfyEcosystemClient : IUmbfyEcosystemClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _httpClient;
    private readonly IOptions<UmbfyEcosystemOptions> _options;
    private readonly ILogger<HttpUmbfyEcosystemClient> _logger;

    public HttpUmbfyEcosystemClient(
        HttpClient httpClient,
        IOptions<UmbfyEcosystemOptions> options,
        ILogger<HttpUmbfyEcosystemClient> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        UmbfyEcosystemOptions value = options.Value;
        int timeoutSeconds = value.TimeoutSeconds <= 0 ? 15 : Math.Min(value.TimeoutSeconds, 60);
        _httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        if (!string.IsNullOrWhiteSpace(value.BaseUrl)
            && Uri.TryCreate(value.BaseUrl.Trim(), UriKind.Absolute, out Uri? baseUri)
            && (baseUri.Scheme == Uri.UriSchemeHttps || baseUri.Scheme == Uri.UriSchemeHttp)
            && _httpClient.BaseAddress is null)
        {
            _httpClient.BaseAddress = baseUri;
        }
    }

    public async Task<UmbfyInstallationRegistrationResult> RegisterInstallationAsync(
        UmbfyInstallationRegistrationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_httpClient.BaseAddress is null)
        {
            return UmbfyInstallationRegistrationResult.Failed("Remote Ecosystem base URL is not configured.");
        }

        try
        {
            using HttpResponseMessage response = await SendWithRetriesAsync(
                    () =>
                    {
                        HttpRequestMessage message = new(HttpMethod.Post, "api/v1/installations/register")
                        {
                            Content = JsonContent.Create(new
                            {
                                installationKey = request.InstallationKey,
                                organizationName = request.OrganizationName,
                                umbracoVersion = request.UmbracoVersion,
                                hubVersion = request.HubVersion,
                                environment = request.Environment ?? "Unknown",
                                packages = request.Packages.Select(p => new { packageId = p.PackageId, version = p.Version }),
                            }, options: JsonOptions),
                        };
                        return message;
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return UmbfyInstallationRegistrationResult.Failed(
                    $"Remote Ecosystem returned {(int)response.StatusCode}.");
            }

            RegisterResponse? body = await response.Content
                .ReadFromJsonAsync<RegisterResponse>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);
            if (body is null
                || body.InstallationId == Guid.Empty
                || body.InstallationKey == Guid.Empty
                || string.IsNullOrWhiteSpace(body.Credential)
                || body.OrganizationId == Guid.Empty)
            {
                return UmbfyInstallationRegistrationResult.Failed("Remote Ecosystem registration response was incomplete.");
            }

            return UmbfyInstallationRegistrationResult.Ok(
                body.InstallationId,
                body.InstallationKey,
                body.Credential,
                body.OrganizationId);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested && ex is OperationCanceledException)
            {
                throw;
            }

            _logger.LogWarning(ex, "UMBFY Ecosystem registration failed.");
            return UmbfyInstallationRegistrationResult.Failed("Remote Ecosystem is unavailable.");
        }
    }

    public async Task<UmbfySubmissionResult> HeartbeatAsync(
        UmbfyInstallationHeartbeatRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        UmbfyEcosystemOptions options = _options.Value;
        if (options.InstallationId is not { } installationId || installationId == Guid.Empty)
        {
            return UmbfySubmissionResult.RemoteRejected("InstallationId is not configured.");
        }

        return await SendAuthenticatedAsync(
                HttpMethod.Post,
                $"api/v1/installations/{installationId}/heartbeat",
                new
                {
                    umbracoVersion = request.UmbracoVersion,
                    hubVersion = request.HubVersion,
                    environment = request.Environment,
                    packages = request.Packages.Select(p => new { packageId = p.PackageId, version = p.Version }),
                },
                cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<UmbfySubmissionResult> SubmitFeedbackAsync(
        UmbfyFeedbackSubmission submission,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);
        return SendAuthenticatedAsync(
            HttpMethod.Post,
            "api/v1/support/submissions",
            new
            {
                clientSubmissionId = submission.Id,
                packageId = submission.PackageId,
                packageVersion = submission.PackageVersion,
                type = submission.Type.ToString(),
                title = submission.Title,
                description = BuildDescription(submission),
                severity = submission.Severity?.ToString(),
                diagnosticsIncluded = submission.IncludeDiagnostics,
                diagnosticsJson = submission.DiagnosticsSnapshotJson,
            },
            cancellationToken);
    }

    public Task<UmbfySubmissionResult> SubmitRatingAsync(
        UmbfyPackageRating rating,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rating);
        string userKeyHash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(rating.LocalUserKey))).ToLowerInvariant();

        return SendAuthenticatedAsync(
            HttpMethod.Put,
            $"api/v1/ratings/{Uri.EscapeDataString(rating.PackageId)}",
            new
            {
                userKeyHash,
                score = rating.Stars,
                comment = rating.Comment,
            },
            cancellationToken);
    }

    public async Task<IReadOnlyList<UmbfyInstallationLicenseDto>> GetInstallationLicensesAsync(
        CancellationToken cancellationToken = default)
    {
        if (_httpClient.BaseAddress is null)
        {
            return [];
        }

        UmbfyEcosystemOptions options = _options.Value;
        if (options.InstallationId is not { } installationId
            || installationId == Guid.Empty
            || options.InstallationKey is not { } key
            || key == Guid.Empty
            || string.IsNullOrWhiteSpace(options.Credential))
        {
            return [];
        }

        try
        {
            using HttpResponseMessage response = await SendWithRetriesAsync(
                    () =>
                    {
                        HttpRequestMessage message = new(
                            HttpMethod.Get,
                            $"api/v1/installations/{installationId:D}/licenses");
                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Key", key.ToString("D"));
                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Credential", options.Credential);
                        return message;
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug(
                    "UMBFY Ecosystem license fetch returned {StatusCode}.",
                    (int)response.StatusCode);
                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
                {
                    // The portal answered: this installation is not (or no longer) connected.
                    return [];
                }

                // No answer about the licences is not the same as no licences.
                throw new HttpRequestException("UMBFY Ecosystem could not be asked for licences.", null, response.StatusCode);
            }

            List<UmbfyInstallationLicenseDto>? body = await response.Content
                .ReadFromJsonAsync<List<UmbfyInstallationLicenseDto>>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);
            return body ?? [];
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException("UMBFY Ecosystem did not answer in time.", ex);
        }
    }

    public async Task<UmbfyInstallationUpdatesDto> GetInstallationUpdatesAsync(
        CancellationToken cancellationToken = default)
    {
        if (_httpClient.BaseAddress is null)
        {
            return UmbfyInstallationUpdatesDto.Unavailable();
        }

        UmbfyEcosystemOptions options = _options.Value;
        if (options.InstallationId is not { } installationId
            || installationId == Guid.Empty
            || options.InstallationKey is not { } key
            || key == Guid.Empty
            || string.IsNullOrWhiteSpace(options.Credential))
        {
            return UmbfyInstallationUpdatesDto.Unavailable();
        }

        try
        {
            using HttpResponseMessage response = await SendWithRetriesAsync(
                    () =>
                    {
                        HttpRequestMessage message = new(
                            HttpMethod.Get,
                            $"api/v1/installations/{installationId:D}/updates");
                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Key", key.ToString("D"));
                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Credential", options.Credential);
                        return message;
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug(
                    "UMBFY Ecosystem updates fetch returned {StatusCode}.",
                    (int)response.StatusCode);
                return UmbfyInstallationUpdatesDto.Unavailable();
            }

            UmbfyInstallationUpdatesDto? body = await response.Content
                .ReadFromJsonAsync<UmbfyInstallationUpdatesDto>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);
            if (body is null)
            {
                return UmbfyInstallationUpdatesDto.Unavailable();
            }

            return new UmbfyInstallationUpdatesDto
            {
                InstallationId = body.InstallationId == Guid.Empty ? installationId : body.InstallationId,
                UmbracoVersion = body.UmbracoVersion,
                HubVersion = body.HubVersion,
                PreferredChannel = body.PreferredChannel,
                Packages = body.Packages ?? [],
                EvaluatedUtc = body.EvaluatedUtc == default ? DateTimeOffset.UtcNow : body.EvaluatedUtc,
                UpdateStatusAvailable = true,
                LastCheckedUtc = DateTimeOffset.UtcNow,
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested && ex is OperationCanceledException)
            {
                throw;
            }

            _logger.LogWarning(ex, "UMBFY Ecosystem updates fetch failed.");
            return UmbfyInstallationUpdatesDto.Unavailable();
        }
    }

    public async Task<UmbfyActivationStartResult> StartActivationAsync(
        UmbfyActivationStartRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        if (_httpClient.BaseAddress is null)
        {
            return UmbfyActivationStartResult.Failed("Remote Ecosystem base URL is not configured.");
        }

        UmbfyEcosystemOptions options = _options.Value;
        if (options.InstallationKey is not { } key
            || key == Guid.Empty
            || string.IsNullOrWhiteSpace(options.Credential))
        {
            return UmbfyActivationStartResult.Failed("Installation credentials are not configured.");
        }

        try
        {
            using HttpResponseMessage response = await SendWithRetriesAsync(
                    () =>
                    {
                        HttpRequestMessage message = new(HttpMethod.Post, "api/v1/installations/activation/start")
                        {
                            Content = JsonContent.Create(
                                new
                                {
                                    displayName = request?.DisplayName,
                                    domain = request?.Domain,
                                },
                                options: JsonOptions),
                        };
                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Key", key.ToString("D"));
                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Credential", options.Credential);
                        return message;
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                string? error = await TryReadErrorAsync(response, cancellationToken).ConfigureAwait(false);
                return UmbfyActivationStartResult.Failed(
                    error ?? $"Remote Ecosystem returned {(int)response.StatusCode}.");
            }

            ActivationStartResponse? body = await response.Content
                .ReadFromJsonAsync<ActivationStartResponse>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);
            if (body is null
                || string.IsNullOrWhiteSpace(body.ActivationUrl)
                || body.ActivationRequestId == Guid.Empty)
            {
                return UmbfyActivationStartResult.Failed("Remote Ecosystem activation response was incomplete.");
            }

            return UmbfyActivationStartResult.Ok(
                body.ActivationRequestId,
                body.ActivationUrl,
                body.ExpiresUtc,
                body.Status ?? "Pending");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested && ex is OperationCanceledException)
            {
                throw;
            }

            _logger.LogWarning(ex, "UMBFY Ecosystem activation start failed.");
            return UmbfyActivationStartResult.Failed("Remote Ecosystem is unavailable.");
        }
    }

    public async Task<UmbfyActivationStatusDto> GetActivationStatusAsync(
        CancellationToken cancellationToken = default)
    {
        if (_httpClient.BaseAddress is null)
        {
            return UmbfyActivationStatusDto.Unavailable();
        }

        UmbfyEcosystemOptions options = _options.Value;
        if (options.InstallationKey is not { } key
            || key == Guid.Empty
            || string.IsNullOrWhiteSpace(options.Credential))
        {
            return UmbfyActivationStatusDto.Unavailable();
        }

        try
        {
            using HttpResponseMessage response = await SendWithRetriesAsync(
                    () =>
                    {
                        HttpRequestMessage message = new(HttpMethod.Get, "api/v1/installations/activation/status");
                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Key", key.ToString("D"));
                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Credential", options.Credential);
                        return message;
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return UmbfyActivationStatusDto.Unavailable();
            }

            UmbfyActivationStatusDto? body = await response.Content
                .ReadFromJsonAsync<UmbfyActivationStatusDto>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);
            return body ?? UmbfyActivationStatusDto.Unavailable();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested && ex is OperationCanceledException)
            {
                throw;
            }

            _logger.LogWarning(ex, "UMBFY Ecosystem activation status poll failed.");
            return UmbfyActivationStatusDto.Unavailable();
        }
    }

    private async Task<UmbfySubmissionResult> SendAuthenticatedAsync<T>(
        HttpMethod method,
        string relativePath,
        T payload,
        CancellationToken cancellationToken)
    {
        if (_httpClient.BaseAddress is null)
        {
            return UmbfySubmissionResult.RemoteUnavailable("Remote Ecosystem base URL is not configured.");
        }

        UmbfyEcosystemOptions options = _options.Value;
        if (options.InstallationKey is not { } key
            || key == Guid.Empty
            || string.IsNullOrWhiteSpace(options.Credential))
        {
            // Not connected yet: the same answer as a site without a platform link.
            return UmbfySubmissionResult.LocalOnly();
        }

        try
        {
            using HttpResponseMessage response = await SendWithRetriesAsync(
                    () =>
                    {
                        HttpRequestMessage message = new(method, relativePath)
                        {
                            Content = JsonContent.Create(payload, options: JsonOptions),
                        };
                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Key", key.ToString("D"));
                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Credential", options.Credential);
                        return message;
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                string? remoteReference = await TryReadIdAsync(response, cancellationToken).ConfigureAwait(false);
                return UmbfySubmissionResult.RemoteSubmitted(remoteReference);
            }

            int code = (int)response.StatusCode;
            if (IsTransient(response.StatusCode))
            {
                return UmbfySubmissionResult.RemoteUnavailable($"Remote Ecosystem returned {code}.");
            }

            return UmbfySubmissionResult.RemoteRejected($"Remote Ecosystem rejected request with {code}.");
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

    private async Task<HttpResponseMessage> SendWithRetriesAsync(
        Func<HttpRequestMessage> createRequest,
        CancellationToken cancellationToken)
    {
        const int maxAttempts = 3;
        HttpResponseMessage? last = null;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            last?.Dispose();
            using HttpRequestMessage request = createRequest();
            last = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (last.IsSuccessStatusCode || !IsTransient(last.StatusCode) || attempt == maxAttempts)
            {
                return last;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(100 * attempt), cancellationToken).ConfigureAwait(false);
        }

        return last!;
    }

    private static bool IsTransient(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            || (int)statusCode >= 500;

    private static async Task<string?> TryReadIdAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (document.RootElement.TryGetProperty("id", out JsonElement idElement))
            {
                return idElement.ToString();
            }

            if (document.RootElement.TryGetProperty("reference", out JsonElement referenceElement))
            {
                return referenceElement.ToString();
            }
        }
        catch (JsonException)
        {
            // Body is optional.
        }

        return null;
    }

    internal static string BuildDescription(UmbfyFeedbackSubmission submission)
    {
        var parts = new List<string> { submission.Description };
        if (!string.IsNullOrWhiteSpace(submission.StepsToReproduce))
        {
            parts.Add("Steps: " + submission.StepsToReproduce);
        }

        if (!string.IsNullOrWhiteSpace(submission.ExpectedBehavior))
        {
            parts.Add("Expected: " + submission.ExpectedBehavior);
        }

        if (!string.IsNullOrWhiteSpace(submission.ActualBehavior))
        {
            parts.Add("Actual: " + submission.ActualBehavior);
        }

        return string.Join("\n\n", parts);
    }

    /// <summary>Whether the site has connected: only then does it send anything by itself.</summary>
    public static bool IsConnected(UmbfyEcosystemOptions options) => IsEnabled(options) && HasCredentials(options);

    public static bool HasCredentials(UmbfyEcosystemOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.InstallationKey is { } key
            && key != Guid.Empty
            && !string.IsNullOrWhiteSpace(options.Credential);
    }

    /// <summary>Whether the site may connect. True on a fresh install; it does not mean it has.</summary>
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

    private static async Task<string?> TryReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using JsonDocument document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (document.RootElement.TryGetProperty("error", out JsonElement errorElement))
            {
                return errorElement.GetString();
            }
        }
        catch (JsonException)
        {
            // optional
        }

        return null;
    }

    private sealed class RegisterResponse
    {
        public Guid InstallationId { get; set; }

        public Guid InstallationKey { get; set; }

        public string? Credential { get; set; }

        public Guid OrganizationId { get; set; }
    }

    private sealed class ActivationStartResponse
    {
        public Guid ActivationRequestId { get; set; }

        public string? ActivationUrl { get; set; }

        public DateTimeOffset ExpiresUtc { get; set; }

        public string? Status { get; set; }
    }
}
