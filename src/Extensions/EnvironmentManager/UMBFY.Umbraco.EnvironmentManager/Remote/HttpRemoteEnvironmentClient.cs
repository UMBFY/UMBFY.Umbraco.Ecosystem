using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Remote;

/// <summary>
/// Read-only HTTP client for remote Environment Manager protocol endpoints.
/// Controllers must not own this transport logic.
/// </summary>
public sealed class HttpRemoteEnvironmentClient : IRemoteEnvironmentClient
{
    public const string HttpClientName = "UMBFY.EnvironmentManager.Remote";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly RemoteEndpointValidator _endpointValidator;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly ILogger<HttpRemoteEnvironmentClient> _logger;

    public HttpRemoteEnvironmentClient(
        IHttpClientFactory httpClientFactory,
        RemoteEndpointValidator endpointValidator,
        IOptionsMonitor<EnvironmentManagerOptions> options,
        ILogger<HttpRemoteEnvironmentClient> logger)
    {
        _httpClientFactory = Ensure.NotNull(httpClientFactory, nameof(httpClientFactory));
        _endpointValidator = Ensure.NotNull(endpointValidator, nameof(endpointValidator));
        _options = Ensure.NotNull(options, nameof(options));
        _logger = Ensure.NotNull(logger, nameof(logger));
    }

    public Task<RemoteIdentityResponse> GetIdentityAsync(
        RemoteConnectionRequest request,
        CancellationToken cancellationToken = default) =>
        GetAsync<RemoteIdentityResponse>(request, "identity", cancellationToken);

    public async Task<EnvironmentHealthReport> GetHealthAsync(
        RemoteConnectionRequest request,
        CancellationToken cancellationToken = default)
    {
        RemoteHealthDto dto = await GetAsync<RemoteHealthDto>(request, "health", cancellationToken)
            .ConfigureAwait(false);

        HealthState overall = Enum.TryParse<HealthState>(dto.Overall, ignoreCase: true, out HealthState parsed)
            ? parsed
            : HealthState.Unknown;

        IEnumerable<HealthCheckResult> checks = (dto.Checks ?? Array.Empty<RemoteHealthCheckDto>())
            .Select(c => new HealthCheckResult(
                c.Key ?? "unknown",
                Enum.TryParse<HealthState>(c.State, ignoreCase: true, out HealthState state)
                    ? state
                    : HealthState.Unknown,
                string.IsNullOrWhiteSpace(c.Description) ? "No description." : c.Description));

        return new EnvironmentHealthReport(overall, checks, DateTimeOffset.UtcNow);
    }

    public async Task<RemoteCapabilitiesResponse> GetCapabilitiesAsync(
        RemoteConnectionRequest request,
        CancellationToken cancellationToken = default)
    {
        RemoteCapabilitiesDto dto = await GetAsync<RemoteCapabilitiesDto>(request, "capabilities", cancellationToken)
            .ConfigureAwait(false);

        return new RemoteCapabilitiesResponse(
            dto.ProtocolVersion,
            dto.Capabilities ?? Array.Empty<string>());
    }

    public async Task<EnvironmentSnapshot> GetSnapshotAsync(
        RemoteConnectionRequest request,
        ContentScope? scope = null,
        CancellationToken cancellationToken = default)
    {
        // Snapshots can be larger — still bounded by HTTP client timeout.
        RemoteSnapshotDto dto = await GetAsync<RemoteSnapshotDto>(request, "snapshot", cancellationToken, scope)
            .ConfigureAwait(false);

        if (!SnapshotSchemaVersion.IsCompatible(dto.SchemaVersion))
        {
            throw new RemoteEnvironmentClientException(
                ConnectionStatus.Incompatible,
                "That site has another version of Environment Manager. Install the same version on both.");
        }

        var items = (dto.Items ?? Array.Empty<RemoteSnapshotItemDto>())
            .Select(i =>
            {
                if (!Enum.TryParse<SnapshotItemKind>(i.Kind, ignoreCase: true, out SnapshotItemKind kind))
                {
                    throw new RemoteEnvironmentClientException(
                        ConnectionStatus.Unavailable,
                        $"Remote snapshot contained unknown item kind '{i.Kind}'.");
                }

                return new SnapshotItem(
                    kind,
                    i.StableKey ?? string.Empty,
                    i.DisplayName ?? i.StableKey ?? kind.ToString(),
                    i.Fingerprint ?? string.Empty,
                    i.Attributes,
                    i.ParentIdentity,
                    i.CanonicalData,
                    i.LogicalAlias);
            })
            .ToArray();

        if (!Enum.TryParse<SnapshotCaptureStatus>(dto.Status, ignoreCase: true, out SnapshotCaptureStatus status))
        {
            status = SnapshotCaptureStatus.Completed;
        }

        return new EnvironmentSnapshot(
            dto.SnapshotId == Guid.Empty ? Guid.NewGuid() : dto.SnapshotId,
            dto.EnvironmentId == Guid.Empty ? Guid.NewGuid() : dto.EnvironmentId,
            dto.CapturedUtc == default ? DateTimeOffset.UtcNow : dto.CapturedUtc,
            dto.SchemaVersion ?? SnapshotSchemaVersion.CurrentLabel,
            items,
            status,
            dto.RemoteEnvironmentIdentity,
            dto.UmbracoVersion,
            dto.PackageVersion,
            dto.StateFingerprint,
            dto.ErrorCode,
            dto.ErrorMessage);
    }

    private async Task<T> GetAsync<T>(
        RemoteConnectionRequest request,
        string relativePath,
        CancellationToken cancellationToken,
        ContentScope? scope = null)
    {
        Ensure.NotNull(request, nameof(request));
        EndpointValidationResult validation = _endpointValidator.Validate(request.Endpoint);
        if (!validation.IsValid || validation.Endpoint is null)
        {
            throw new RemoteEnvironmentClientException(
                ConnectionStatus.Unavailable,
                validation.Error ?? "Invalid endpoint.");
        }

        if (request.AuthenticationType == AuthenticationType.ApiKey
            && string.IsNullOrWhiteSpace(request.ApiKey))
        {
            throw new RemoteEnvironmentClientException(
                ConnectionStatus.NotConfigured,
                "API key is not configured for this environment.");
        }

        HttpClient client = _httpClientFactory.CreateClient(HttpClientName);
        int timeoutSeconds = Math.Clamp(_options.CurrentValue.ConnectionTimeoutSeconds, 1, 60);
        if (scope is not null)
        {
            // Reading a tree and hashing its files takes longer than answering a question about the site.
            timeoutSeconds = 120;
        }

        client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        Uri baseUri = validation.Endpoint.AbsoluteUri.EndsWith('/')
            ? validation.Endpoint
            : new Uri(validation.Endpoint.AbsoluteUri + "/");
        Uri requestUri = new(baseUri, EnvironmentManagerConstants.RemoteProtocolRoutePrefix.TrimStart('/') + "/" + relativePath);

        using var message = new HttpRequestMessage(scope is null ? HttpMethod.Get : HttpMethod.Post, requestUri);
        if (scope is not null)
        {
            message.Content = JsonContent.Create(scope);
        }

        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        ApplyAuthentication(message, request);

        try
        {
            using HttpResponseMessage response = await client
                .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.Unauthorized
                || response.StatusCode == HttpStatusCode.Forbidden)
            {
                throw new RemoteEnvironmentClientException(
                    ConnectionStatus.Unauthorized,
                    "Unauthorized — remote Environment Manager rejected the credentials.");
            }

            if (scope is not null && response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotFound)
            {
                throw new RemoteEnvironmentClientException(
                    ConnectionStatus.Incompatible,
                    "Its Environment Manager cannot transfer content yet. Update the package there.");
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new RemoteEnvironmentClientException(
                    ConnectionStatus.Unavailable,
                    "Environment Manager not installed or remote protocol endpoint was not found.");
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new RemoteEnvironmentClientException(
                    ConnectionStatus.Unavailable,
                    $"Remote Environment Manager returned {(int)response.StatusCode}.");
            }

            T? body;
            try
            {
                body = await response.Content
                    .ReadFromJsonAsync<T>(JsonOptions, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Invalid JSON from remote Environment Manager at {Uri}.", requestUri);
                throw new RemoteEnvironmentClientException(
                    ConnectionStatus.Unavailable,
                    "Remote Environment Manager returned invalid JSON.",
                    ex);
            }

            if (body is null)
            {
                throw new RemoteEnvironmentClientException(
                    ConnectionStatus.Unavailable,
                    "Remote Environment Manager returned an empty response.");
            }

            return body;
        }
        catch (RemoteEnvironmentClientException)
        {
            throw;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new RemoteEnvironmentClientException(
                ConnectionStatus.Unavailable,
                "Connection timed out.",
                ex);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            string detail = ex.Message.Contains("Redirect", StringComparison.OrdinalIgnoreCase)
                ? ex.Message
                : "Remote unavailable — network or DNS failure.";
            throw new RemoteEnvironmentClientException(ConnectionStatus.Unavailable, detail, ex);
        }
    }

    private static void ApplyAuthentication(HttpRequestMessage message, RemoteConnectionRequest request)
    {
        if (request.AuthenticationType != AuthenticationType.ApiKey
            || string.IsNullOrWhiteSpace(request.ApiKey))
        {
            return;
        }

        message.Headers.TryAddWithoutValidation(
            EnvironmentManagerConstants.ApiKeyHeaderName,
            request.ApiKey);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", request.ApiKey);
    }

    private sealed class RemoteHealthDto
    {
        public string? Overall { get; set; }

        public RemoteHealthCheckDto[]? Checks { get; set; }
    }

    private sealed class RemoteHealthCheckDto
    {
        public string? Key { get; set; }

        public string? State { get; set; }

        public string? Description { get; set; }
    }

    private sealed class RemoteCapabilitiesDto
    {
        public int ProtocolVersion { get; set; }

        public string[]? Capabilities { get; set; }
    }

    private sealed class RemoteSnapshotDto
    {
        public Guid SnapshotId { get; set; }

        public Guid EnvironmentId { get; set; }

        public DateTimeOffset CapturedUtc { get; set; }

        public string? SchemaVersion { get; set; }

        public string? Status { get; set; }

        public string? RemoteEnvironmentIdentity { get; set; }

        public string? UmbracoVersion { get; set; }

        public string? PackageVersion { get; set; }

        public string? StateFingerprint { get; set; }

        public string? ErrorCode { get; set; }

        public string? ErrorMessage { get; set; }

        public RemoteSnapshotItemDto[]? Items { get; set; }
    }

    private sealed class RemoteSnapshotItemDto
    {
        public string? Kind { get; set; }

        public string? StableKey { get; set; }

        public string? DisplayName { get; set; }

        public string? Fingerprint { get; set; }

        public string? ParentIdentity { get; set; }

        public string? CanonicalData { get; set; }

        public string? LogicalAlias { get; set; }

        public Dictionary<string, string>? Attributes { get; set; }
    }
}

public sealed class RemoteEnvironmentClientException : Exception
{
    public RemoteEnvironmentClientException(ConnectionStatus status, string message, Exception? inner = null)
        : base(message, inner)
    {
        Status = status;
    }

    public ConnectionStatus Status { get; }
}
