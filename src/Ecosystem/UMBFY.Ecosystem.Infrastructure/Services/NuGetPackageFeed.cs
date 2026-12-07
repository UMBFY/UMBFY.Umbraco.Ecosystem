using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <inheritdoc />
public sealed class NuGetPackageFeed : IPackageFeed
{
    private readonly HttpClient _http;
    private readonly EcosystemPackageFeedOptions _options;

    public NuGetPackageFeed(HttpClient http, IOptions<EcosystemPackageFeedOptions> options)
    {
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task<IReadOnlyList<PublishedPackage>> ListPublishedAsync(
        CancellationToken cancellationToken = default)
    {
        string prefix = _options.PackageIdPrefix ?? string.Empty;
        string query = string.Format(
            CultureInfo.InvariantCulture,
            "{0}?q={1}&prerelease={2}&take=100&semVerLevel=2.0.0",
            _options.SearchUrl.TrimEnd('/'),
            Uri.EscapeDataString(prefix.TrimEnd('.')),
            _options.IncludePrerelease ? "true" : "false");

        SearchResponse? response = await _http
            .GetFromJsonAsync<SearchResponse>(query, cancellationToken)
            .ConfigureAwait(false);

        if (response?.Data is null)
        {
            return [];
        }

        // The feed matches on words, so a search for "UMBFY.Umbraco" can return anything whose
        // description mentions it. Only an exact id prefix decides what belongs to us.
        return response.Data
            .Where(x => !string.IsNullOrWhiteSpace(x.Id)
                && x.Id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(x => new PublishedPackage(
                x.Id!,
                string.IsNullOrWhiteSpace(x.Version) ? null : x.Version,
                string.IsNullOrWhiteSpace(x.Title) ? null : x.Title,
                string.IsNullOrWhiteSpace(x.Description) ? null : x.Description,
                string.IsNullOrWhiteSpace(x.ProjectUrl) ? null : x.ProjectUrl))
            .ToList();
    }

    private sealed class SearchResponse
    {
        [JsonPropertyName("data")]
        public List<SearchHit>? Data { get; set; }
    }

    private sealed class SearchHit
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("version")]
        public string? Version { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("projectUrl")]
        public string? ProjectUrl { get; set; }
    }
}
