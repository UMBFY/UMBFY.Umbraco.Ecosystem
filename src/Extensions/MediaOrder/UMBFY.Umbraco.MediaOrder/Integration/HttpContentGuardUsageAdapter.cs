using System.Net.Http.Json;
using Microsoft.Extensions.Logging;

namespace UMBFY.Umbraco.MediaOrder.Integration;

/// <summary>
/// Optional usage adapter that queries Content Guard's <c>where-used</c> endpoint over HTTP.
/// <para>
/// This keeps Media Order packages decoupled from the Content Guard project while still
/// enabling the "potentially unused" smart collection when the two packages run in the same host.
/// It is intentionally conservative: any transport, auth, or parsing failure degrades to
/// "usage unknown" (empty result) so the UI never reports a referenced asset as unused.
/// </para>
/// <para>
/// Use <see cref="TryCreate"/> to construct only when a base address is configured; otherwise
/// the host should fall back to <see cref="NullContentGuardUsageAdapter"/>.
/// </para>
/// </summary>
public sealed class HttpContentGuardUsageAdapter : IContentGuardUsageAdapter
{
    public const string HttpClientName = "UMBFY.MediaOrder.ContentGuard";

    private const string WhereUsedPath = "umbraco/umbfy/content-guard/where-used";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<HttpContentGuardUsageAdapter> _logger;

    public HttpContentGuardUsageAdapter(
        IHttpClientFactory httpClientFactory,
        ILogger<HttpContentGuardUsageAdapter> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public bool IsAvailable => true;

    public async Task<IReadOnlyCollection<Guid>> GetPotentiallyUnusedAsync(
        IEnumerable<Guid> mediaKeys,
        CancellationToken cancellationToken = default)
    {
        Guid[] keys = mediaKeys.Distinct().Where(k => k != Guid.Empty).ToArray();
        if (keys.Length == 0)
            return [];

        try
        {
            HttpClient client = _httpClientFactory.CreateClient(HttpClientName);
            if (client.BaseAddress is null)
                return [];

            using HttpResponseMessage response = await client
                .PostAsJsonAsync(WhereUsedPath, new { mediaKeys = keys }, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                return [];

            WhereUsedBatchResponse? payload = await response.Content
                .ReadFromJsonAsync<WhereUsedBatchResponse>(cancellationToken)
                .ConfigureAwait(false);

            if (payload?.Results is null)
                return [];

            return payload.Results
                .Where(r => r.ReferenceCount == 0)
                .Select(r => r.MediaKey)
                .Where(k => k != Guid.Empty)
                .ToArray();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Degrade to "unknown" — never fabricate usage state.
            _logger.LogDebug(ex, "Media Order Content Guard usage lookup failed; treating usage as unknown");
            return [];
        }
    }

    public async Task<int?> GetReferenceCountAsync(Guid mediaKey, CancellationToken cancellationToken = default)
    {
        if (mediaKey == Guid.Empty)
            return null;

        try
        {
            HttpClient client = _httpClientFactory.CreateClient(HttpClientName);
            if (client.BaseAddress is null)
                return null;

            using HttpResponseMessage response = await client
                .GetAsync($"{WhereUsedPath}?mediaKey={mediaKey}", cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                return null;

            WhereUsedItemResponse? payload = await response.Content
                .ReadFromJsonAsync<WhereUsedItemResponse>(cancellationToken)
                .ConfigureAwait(false);

            return payload?.ReferenceCount;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Media Order Content Guard reference count lookup failed for {MediaKey}", mediaKey);
            return null;
        }
    }

    /// <summary>
    /// Returns an adapter only when integration is enabled; otherwise <c>null</c> so the caller
    /// can fall back to <see cref="NullContentGuardUsageAdapter"/>.
    /// </summary>
    public static IContentGuardUsageAdapter? TryCreate(
        bool integrationEnabled,
        IHttpClientFactory httpClientFactory,
        ILogger<HttpContentGuardUsageAdapter> logger) =>
        integrationEnabled ? new HttpContentGuardUsageAdapter(httpClientFactory, logger) : null;

    private sealed class WhereUsedBatchResponse
    {
        public List<WhereUsedItemResponse>? Results { get; set; }
    }

    private sealed class WhereUsedItemResponse
    {
        public Guid MediaKey { get; set; }

        public int ReferenceCount { get; set; }
    }
}
