using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Configuration;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Hub.UsageStatistics;

/// <summary>
/// "Share anonymous usage statistics" (<c>UMBFY:Hub:UsageStatistics</c>). Off until an administrator turns it on;
/// <see cref="Allowed"/> = false removes the option for everyone.
/// </summary>
public sealed class UmbfyHubUsageStatisticsOptions
{
    public const string SectionName = "UMBFY:Hub:UsageStatistics";

    public bool Allowed { get; set; } = true;

    /// <summary>Base URL of the UMBFY API (https only).</summary>
    public string Endpoint { get; set; } = "https://api.umbfy.com/";

    /// <summary>Days between reports (1–30). Default 7.</summary>
    public int IntervalDays { get; set; } = 7;
}

/// <summary>The site's decision, kept in Umbraco's key-value table so every server of a site shares it.</summary>
public sealed class UmbfyUsageConsent
{
    public bool Enabled { get; set; }

    /// <summary>Random id made when the option is turned on; dropped when it is turned off.</summary>
    public Guid? AnonymousId { get; set; }

    public DateTimeOffset? DecidedUtc { get; set; }

    public DateTimeOffset? LastSentUtc { get; set; }
}

public interface IUmbfyUsageConsentStore
{
    UmbfyUsageConsent? Load();

    void Save(UmbfyUsageConsent consent);
}

/// <summary>Stores the consent as JSON under one key of Umbraco's key-value table (shared by load-balanced servers).</summary>
public sealed class KeyValueUmbfyUsageConsentStore : IUmbfyUsageConsentStore
{
    public const string Key = "UMBFY.Hub.UsageStatistics";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly IKeyValueService _keyValues;

    public KeyValueUmbfyUsageConsentStore(IKeyValueService keyValues) => _keyValues = keyValues;

    public UmbfyUsageConsent? Load()
    {
        string? raw = _keyValues.GetValue(Key);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<UmbfyUsageConsent>(raw, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Save(UmbfyUsageConsent consent) => _keyValues.SetValue(Key, JsonSerializer.Serialize(consent, Json));
}

/// <summary>What the Settings card and the dashboard prompt show.</summary>
public sealed record UmbfyUsageStatus(
    bool Allowed,
    bool Connected,
    bool Decided,
    bool Enabled,
    DateTimeOffset? LastSentUtc,
    object Preview);

/// <summary>
/// Builds, previews and sends the anonymous report: a random id, Umbraco and Hub versions, the environment name and the
/// installed UMBFY packages with their versions. Never the domain, organisation, users or content. Connected sites
/// don't send it: their heartbeat already reports the same to their own account.
/// </summary>
public sealed class UmbfyUsageStatisticsService
{
    public const string HttpClientName = "UMBFY.Hub.UsageStatistics";
    public const string Path = "api/v1/public/usage";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IUmbfyUsageConsentStore _store;
    private readonly IUmbfyPackageRegistry _registry;
    private readonly IOptions<UmbfyHubUsageStatisticsOptions> _options;
    private readonly IOptions<UmbfyEcosystemOptions> _ecosystem;
    private readonly IHttpClientFactory _httpClients;
    private readonly IHostEnvironment _host;
    private readonly IUmbracoVersion? _umbracoVersion;
    private readonly ILogger<UmbfyUsageStatisticsService> _logger;

    public UmbfyUsageStatisticsService(
        IUmbfyUsageConsentStore store,
        IUmbfyPackageRegistry registry,
        IOptions<UmbfyHubUsageStatisticsOptions> options,
        IOptions<UmbfyEcosystemOptions> ecosystem,
        IHttpClientFactory httpClients,
        IHostEnvironment host,
        ILogger<UmbfyUsageStatisticsService> logger,
        IUmbracoVersion? umbracoVersion = null)
    {
        _store = store;
        _registry = registry;
        _options = options;
        _ecosystem = ecosystem;
        _httpClients = httpClients;
        _host = host;
        _logger = logger;
        _umbracoVersion = umbracoVersion;
    }

    public bool Allowed => EndpointUri(_options.Value) is not null;

    public bool Connected => HttpUmbfyEcosystemClient.IsConnected(_ecosystem.Value);

    public UmbfyUsageStatus GetStatus()
    {
        UmbfyUsageConsent? consent = _store.Load();
        return new UmbfyUsageStatus(
            Allowed,
            Connected,
            Decided: consent?.DecidedUtc is not null,
            Enabled: consent?.Enabled == true,
            consent?.LastSentUtc,
            BuildBody(consent?.AnonymousId ?? Guid.Empty));
    }

    /// <summary>Records the administrator's choice. Turning it off forgets the id; turning it on again makes a new one.</summary>
    public UmbfyUsageStatus SetEnabled(bool enabled, DateTimeOffset now)
    {
        UmbfyUsageConsent consent = _store.Load() ?? new UmbfyUsageConsent();
        consent.Enabled = enabled;
        consent.DecidedUtc = now;
        consent.AnonymousId = enabled ? consent.AnonymousId ?? Guid.NewGuid() : null;
        if (!enabled)
        {
            consent.LastSentUtc = null;
        }

        _store.Save(consent);
        return GetStatus();
    }

    /// <summary>Whether a report is due at <paramref name="now"/>.</summary>
    public static bool IsDue(UmbfyUsageConsent? consent, DateTimeOffset now, int intervalDays) =>
        consent is { Enabled: true, AnonymousId: not null }
        && (consent.LastSentUtc is null || now - consent.LastSentUtc.Value >= TimeSpan.FromDays(Math.Clamp(intervalDays, 1, 30)));

    /// <summary>Sends when allowed, turned on, not connected and due. Returns whether a report was accepted.</summary>
    public async Task<bool> SendIfDueAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        UmbfyHubUsageStatisticsOptions options = _options.Value;
        Uri? endpoint = EndpointUri(options);
        UmbfyUsageConsent? consent = _store.Load();
        if (endpoint is null || Connected || !IsDue(consent, now, options.IntervalDays))
        {
            return false;
        }

        try
        {
            HttpClient client = _httpClients.CreateClient(HttpClientName);
            client.Timeout = TimeSpan.FromSeconds(15);
            using HttpResponseMessage response = await client
                .PostAsJsonAsync(endpoint, BuildBody(consent!.AnonymousId!.Value), Json, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Anonymous usage report not accepted ({Status}).", (int)response.StatusCode);
                return false;
            }

            // Re-read: an administrator may have turned it off while the report was in flight.
            UmbfyUsageConsent? latest = _store.Load();
            if (latest is { Enabled: true } && latest.AnonymousId == consent.AnonymousId)
            {
                latest.LastSentUtc = now;
                _store.Save(latest);
            }

            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Anonymous usage report could not be sent: {Reason}", ex.GetType().Name);
            return false;
        }
    }

    /// <summary>The exact JSON body (also shown to the administrator as the preview).</summary>
    public object BuildBody(Guid anonymousId) => new
    {
        anonymousId,
        umbracoVersion = _umbracoVersion?.SemanticVersion?.ToString(),
        hubVersion = UmbfyPackageVersion.FromType(typeof(HubUmbfyPackage)),
        environment = NormalizeEnvironment(_host.EnvironmentName),
        packages = _registry.GetAll()
            .OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
            .Select(p => new { id = p.Id, version = p.Version })
            .ToArray(),
    };

    public static string NormalizeEnvironment(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "production" => "Production",
        "staging" => "Staging",
        "development" => "Development",
        _ => "Unknown",
    };

    public static Uri? EndpointUri(UmbfyHubUsageStatisticsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.Allowed || string.IsNullOrWhiteSpace(options.Endpoint))
        {
            return null;
        }

        string baseUrl = options.Endpoint.Trim();
        if (!baseUrl.EndsWith('/'))
        {
            baseUrl += "/";
        }

        return Uri.TryCreate(baseUrl, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(uri.UserInfo)
            ? new Uri(uri, Path)
            : null;
    }
}
