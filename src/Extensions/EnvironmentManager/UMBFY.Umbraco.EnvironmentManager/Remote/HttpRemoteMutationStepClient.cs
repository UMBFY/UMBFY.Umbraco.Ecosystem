using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Remote;

/// <summary>
/// Posts one promotion step to the remote mutation/step contract.
/// Uses the same endpoint allow-list, API key header, and redirect policy as remote reads.
/// </summary>
public sealed class HttpRemoteMutationStepClient : IRemoteMutationStepClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly RemoteEndpointValidator _endpointValidator;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly ILogger<HttpRemoteMutationStepClient> _logger;

    public HttpRemoteMutationStepClient(
        IHttpClientFactory httpClientFactory,
        RemoteEndpointValidator endpointValidator,
        IOptionsMonitor<EnvironmentManagerOptions> options,
        ILogger<HttpRemoteMutationStepClient> logger)
    {
        _httpClientFactory = Ensure.NotNull(httpClientFactory, nameof(httpClientFactory));
        _endpointValidator = Ensure.NotNull(endpointValidator, nameof(endpointValidator));
        _options = Ensure.NotNull(options, nameof(options));
        _logger = Ensure.NotNull(logger, nameof(logger));
    }

    public async Task<StepResult> ExecuteAsync(
        RemoteConnectionRequest connection,
        RemoteMutationStepRequest step,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotNull(connection, nameof(connection));
        Ensure.NotNull(step, nameof(step));
        EndpointValidationResult validation = _endpointValidator.Validate(connection.Endpoint);
        if (!validation.IsValid || validation.Endpoint is null)
        {
            return Fail(step, DeploymentFailureCode.PlanInvalid, validation.Error ?? "Invalid endpoint.");
        }

        if (connection.AuthenticationType == AuthenticationType.ApiKey && string.IsNullOrWhiteSpace(connection.ApiKey))
        {
            return Fail(step, DeploymentFailureCode.PlanInvalid, "API key is not configured for this environment.");
        }

        HttpClient client = _httpClientFactory.CreateClient(HttpRemoteEnvironmentClient.HttpClientName);
        int timeoutSeconds = Math.Clamp(Math.Max(_options.CurrentValue.ConnectionTimeoutSeconds, 60), 1, 120);
        client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        Uri baseUri = validation.Endpoint.AbsoluteUri.EndsWith('/')
            ? validation.Endpoint
            : new Uri(validation.Endpoint.AbsoluteUri + "/");
        Uri requestUri = new(baseUri, EnvironmentManagerConstants.RemoteProtocolRoutePrefix.TrimStart('/') + "/mutation/step");

        var body = new
        {
            step.DeploymentId,
            step.StepFingerprint,
            step.ExpectedTargetIdentity,
            Operation = step.Operation.ToString(),
            Kind = step.Kind.ToString(),
            step.Identity,
            step.LogicalAlias,
            step.ExpectedFingerprint,
            step.CanonicalData,
        };

        using var message = new HttpRequestMessage(HttpMethod.Post, requestUri);
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        message.Content = JsonContent.Create(body, options: JsonOptions);
        if (connection.AuthenticationType == AuthenticationType.ApiKey && !string.IsNullOrWhiteSpace(connection.ApiKey))
        {
            message.Headers.TryAddWithoutValidation(EnvironmentManagerConstants.ApiKeyHeaderName, connection.ApiKey);
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", connection.ApiKey);
        }

        try
        {
            using HttpResponseMessage response = await client
                .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            string payload = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            RemoteStepDto? parsed = null;
            if (!string.IsNullOrWhiteSpace(payload))
            {
                try
                {
                    parsed = JsonSerializer.Deserialize<RemoteStepDto>(payload, JsonOptions);
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Remote mutation step returned invalid JSON.");
                }
            }

            if (response.StatusCode is HttpStatusCode.Forbidden && !string.IsNullOrWhiteSpace(parsed?.Message))
            {
                return Fail(step, DeploymentFailureCode.PlanInvalid, parsed.Message);
            }

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return Fail(step, DeploymentFailureCode.PlanInvalid, "Remote mutation was rejected. The API key was not accepted.");
            }

            if (!response.IsSuccessStatusCode)
            {
                string code = parsed?.ErrorCode ?? parsed?.FailureCode ?? $"HTTP {(int)response.StatusCode}";
                DeploymentFailureCode failure = Enum.TryParse(code, ignoreCase: true, out DeploymentFailureCode mapped)
                    ? mapped
                    : DeploymentFailureCode.MutationFailed;
                return Fail(step, failure, parsed?.Message ?? $"Remote mutation step returned {code}.");
            }

            if (parsed is null)
            {
                return Fail(step, DeploymentFailureCode.MutationFailed, "Remote mutation step returned an empty response.");
            }

            DeploymentFailureCode remoteFailure = DeploymentFailureCode.None;
            if (!parsed.Success && !Enum.TryParse(parsed.FailureCode, ignoreCase: true, out remoteFailure))
            {
                remoteFailure = DeploymentFailureCode.MutationFailed;
            }

            return new StepResult(
                parsed.Success,
                step.Operation,
                step.Kind,
                step.Identity,
                null,
                step.ExpectedFingerprint,
                parsed.ObservedFingerprint,
                string.IsNullOrWhiteSpace(parsed.Message)
                    ? parsed.Success ? "Remote step succeeded." : "Remote step failed."
                    : parsed.Message,
                parsed.Success ? DeploymentFailureCode.None : remoteFailure);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            return Fail(step, DeploymentFailureCode.MutationFailed, "Remote mutation step timed out.", ex.Message);
        }
        catch (HttpRequestException ex)
        {
            return Fail(step, DeploymentFailureCode.MutationFailed, "Remote mutation step could not reach the target.", ex.Message);
        }
    }

    private static StepResult Fail(
        RemoteMutationStepRequest step,
        DeploymentFailureCode code,
        string message,
        string? evidence = null) =>
        new(false, step.Operation, step.Kind, step.Identity, null, step.ExpectedFingerprint, null, message, code, evidence);

    private sealed class RemoteStepDto
    {
        public bool Success { get; set; }

        public string? Message { get; set; }

        public string? FailureCode { get; set; }

        public string? ErrorCode { get; set; }

        public string? ObservedFingerprint { get; set; }
    }
}
