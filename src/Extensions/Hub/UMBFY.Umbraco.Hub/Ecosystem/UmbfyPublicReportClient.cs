using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>Sends one report from a website that is not connected to UMBFY, because the editor asked for it.</summary>
public interface IUmbfyPublicReportClient
{
    /// <summary>Whether the option can be offered (turned on and pointing at an https endpoint).</summary>
    bool IsAvailable { get; }

    Task<UmbfySubmissionResult> SendAsync(UmbfyFeedbackSubmission submission, string? contactEmail, CancellationToken cancellationToken = default);
}

/// <summary>
/// Posts to <c>/api/v1/public/support-reports</c>. Only the report, its package, versions and (when the editor included
/// them) sanitised diagnostics are sent, plus the reply address if the editor typed one. No credentials, no domain.
/// </summary>
public sealed class UmbfyPublicReportClient : IUmbfyPublicReportClient
{
    public const string HttpClientName = "UMBFY.Hub.PublicReports";
    public const string Path = "api/v1/public/support-reports";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _httpClients;
    private readonly IOptions<UmbfyHubPublicReportOptions> _options;
    private readonly ILogger<UmbfyPublicReportClient> _logger;

    public UmbfyPublicReportClient(
        IHttpClientFactory httpClients,
        IOptions<UmbfyHubPublicReportOptions> options,
        ILogger<UmbfyPublicReportClient> logger)
    {
        _httpClients = httpClients ?? throw new ArgumentNullException(nameof(httpClients));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public bool IsAvailable => EndpointUri(_options.Value) is not null;

    /// <summary>The endpoint when the option is on and the URL is absolute https without credentials; otherwise null.</summary>
    public static Uri? EndpointUri(UmbfyHubPublicReportOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.Enabled || string.IsNullOrWhiteSpace(options.Endpoint))
        {
            return null;
        }

        string baseUrl = options.Endpoint.Trim();
        if (!baseUrl.EndsWith('/'))
        {
            baseUrl += "/";
        }

        return Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && string.IsNullOrEmpty(uri.UserInfo)
            ? new Uri(uri, Path)
            : null;
    }

    /// <summary>The JSON body (pure, so the contract test and the client share it).</summary>
    public static object BuildBody(UmbfyFeedbackSubmission submission, string? contactEmail)
    {
        ArgumentNullException.ThrowIfNull(submission);
        return new
        {
            clientSubmissionId = submission.Id,
            type = submission.Type.ToString(),
            title = submission.Title,
            description = HttpUmbfyEcosystemClient.BuildDescription(submission),
            severity = submission.Severity?.ToString(),
            packageId = submission.PackageId,
            packageVersion = submission.PackageVersion,
            umbracoVersion = submission.Environment?.UmbracoVersion,
            hubVersion = submission.Environment?.HubVersion,
            installedPackages = submission.Environment?.InstalledPackages ?? [],
            contactEmail = string.IsNullOrWhiteSpace(contactEmail) ? null : contactEmail.Trim(),
            diagnosticsIncluded = submission.IncludeDiagnostics && submission.DiagnosticsSnapshotJson is not null,
            diagnosticsJson = submission.IncludeDiagnostics ? submission.DiagnosticsSnapshotJson : null,
        };
    }

    public async Task<UmbfySubmissionResult> SendAsync(
        UmbfyFeedbackSubmission submission,
        string? contactEmail,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(submission);
        UmbfyHubPublicReportOptions options = _options.Value;
        Uri? endpoint = EndpointUri(options);
        if (endpoint is null)
        {
            return UmbfySubmissionResult.LocalOnly("Sending reports to UMBFY is turned off on this site.");
        }

        try
        {
            HttpClient client = _httpClients.CreateClient(HttpClientName);
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 1, 60));
            using HttpResponseMessage response = await client
                .PostAsJsonAsync(endpoint, BuildBody(submission, contactEmail), JsonOptions, cancellationToken)
                .ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                string? remoteId = null;
                try
                {
                    using JsonDocument doc = await JsonDocument
                        .ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false), cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    remoteId = doc.RootElement.TryGetProperty("id", out JsonElement id) ? id.GetString() : null;
                }
                catch (JsonException)
                {
                    // The id is informative only.
                }

                return UmbfySubmissionResult.RemoteSubmitted(remoteId ?? string.Empty, "Sent to UMBFY.");
            }

            return response.StatusCode switch
            {
                HttpStatusCode.TooManyRequests => UmbfySubmissionResult.RemoteUnavailable("UMBFY received many reports from this address; try again in an hour."),
                HttpStatusCode.BadRequest => UmbfySubmissionResult.RemoteRejected("UMBFY could not accept this report. Check the title and description."),
                _ => UmbfySubmissionResult.RemoteUnavailable($"UMBFY is not reachable right now ({(int)response.StatusCode})."),
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Public report {FeedbackId} could not be sent: {Reason}", submission.Id, ex.GetType().Name);
            return UmbfySubmissionResult.RemoteUnavailable("UMBFY is not reachable right now.");
        }
    }
}
