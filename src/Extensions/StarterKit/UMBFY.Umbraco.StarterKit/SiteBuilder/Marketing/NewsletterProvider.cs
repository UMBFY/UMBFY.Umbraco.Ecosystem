using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;

/// <summary>
/// A newsletter / CRM tool. Implementations only talk to their own fixed API hosts and never log
/// API keys or full email addresses. A future first-party mailer plugs in as another provider.
/// </summary>
public interface INewsletterProvider
{
    /// <summary>Configuration id, e.g. <c>mailchimp</c>.</summary>
    string Id { get; }

    /// <summary>Product name shown to editors.</summary>
    string Name { get; }

    /// <summary>What the tool calls a list: "Audience", "List", "Form", "Group".</summary>
    string ListLabel { get; }

    /// <summary>Configuration problem (missing key, bad URL…) or null when the connection looks usable.</summary>
    string? Validate(MarketingConnectionOptions connection);

    /// <summary>Whether this connection can send a confirmation email itself (double opt-in).</summary>
    DoubleOptInSupport DoubleOptIn(MarketingConnectionOptions connection);

    /// <summary>The lists editors can choose from (empty when the tool or key cannot list them).</summary>
    Task<IReadOnlyList<NewsletterList>> GetListsAsync(MarketingConnectionOptions connection, CancellationToken cancellationToken);

    Task<NewsletterResult> SubscribeAsync(MarketingConnectionOptions connection, NewsletterSubscription subscription, CancellationToken cancellationToken);
}

public enum DoubleOptInSupport
{
    /// <summary>The tool cannot send a confirmation email through its API.</summary>
    None,

    /// <summary>The site chooses: the tool sends a confirmation email when asked.</summary>
    OnRequest,

    /// <summary>The list / form decides in the tool's own settings.</summary>
    ToolSettings,
}

public sealed record NewsletterList(string Id, string Name);

/// <summary>A signup to deliver. Names, tags and attribution are optional.</summary>
public sealed record NewsletterSubscription(
    string Email,
    string? FirstName,
    string? LastName,
    string ListId,
    bool DoubleOptIn,
    IReadOnlyList<string> Tags,
    string? SourceUrl,
    string? SourceName,
    string? ConsentText,
    DateTimeOffset ConsentAt,
    IReadOnlyDictionary<string, string> Attribution,
    string? IpAddress = null,
    string? TrackingToken = null);

public enum NewsletterOutcome
{
    /// <summary>Delivered (subscribed, updated, or a confirmation email was sent).</summary>
    Delivered,

    /// <summary>The tool refused this address for good (invalid, previously deleted, compliance hold). Not retried.</summary>
    Rejected,

    /// <summary>Temporary or configuration problem. Retried.</summary>
    Failed,
}

/// <summary>Result of a delivery. <see cref="Detail"/> is for logs and the backoffice, never for visitors.</summary>
public sealed record NewsletterResult(NewsletterOutcome Outcome, string Detail)
{
    public static NewsletterResult Delivered(string detail) => new(NewsletterOutcome.Delivered, detail);

    public static NewsletterResult Rejected(string detail) => new(NewsletterOutcome.Rejected, detail);

    public static NewsletterResult Failed(string detail) => new(NewsletterOutcome.Failed, detail);
}

/// <summary>A non-success HTTP response from a marketing tool.</summary>
public sealed class MarketingApiException : Exception
{
    public MarketingApiException(HttpStatusCode status, string body)
        : base($"HTTP {(int)status}")
    {
        Status = status;
        Body = body.Length > 2000 ? body[..2000] : body;
    }

    public HttpStatusCode Status { get; }

    public string Body { get; }

    /// <summary>Best-effort error text from the body (title/detail/message), for logs.</summary>
    public string Summary
    {
        get
        {
            try
            {
                if (JsonNode.Parse(Body) is JsonObject o)
                {
                    foreach (string key in new[] { "title", "detail", "message", "error", "errors" })
                    {
                        if (o[key] is { } value)
                        {
                            string text = value is JsonValue ? value.ToString() : value.ToJsonString();
                            return $"HTTP {(int)Status}: {(text.Length > 300 ? text[..300] : text)}";
                        }
                    }
                }
            }
            catch (JsonException)
            {
            }

            return $"HTTP {(int)Status}";
        }
    }
}

/// <summary>Shared HTTP plumbing for providers.</summary>
public abstract class NewsletterProviderBase : INewsletterProvider
{
    public const string HttpClientName = "UMBFY.StarterKit.Marketing";

    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _http;

    protected NewsletterProviderBase(IHttpClientFactory http) => _http = http;

    public abstract string Id { get; }

    public abstract string Name { get; }

    public abstract string ListLabel { get; }

    public abstract string? Validate(MarketingConnectionOptions connection);

    public virtual DoubleOptInSupport DoubleOptIn(MarketingConnectionOptions connection) => DoubleOptInSupport.None;

    public abstract Task<IReadOnlyList<NewsletterList>> GetListsAsync(MarketingConnectionOptions connection, CancellationToken cancellationToken);

    public async Task<NewsletterResult> SubscribeAsync(
        MarketingConnectionOptions connection,
        NewsletterSubscription subscription,
        CancellationToken cancellationToken)
    {
        if (Validate(connection) is { } problem)
        {
            return NewsletterResult.Failed("Connection not configured: " + problem);
        }

        try
        {
            return await SubscribeCoreAsync(connection, subscription, cancellationToken).ConfigureAwait(false);
        }
        catch (MarketingApiException ex) when (ex.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return NewsletterResult.Failed($"{Name} refused the API key ({ex.Summary}). Check the connection's ApiKey.");
        }
        catch (MarketingApiException ex)
        {
            return NewsletterResult.Failed(ex.Summary);
        }
        catch (HttpRequestException ex)
        {
            return NewsletterResult.Failed($"{Name} could not be reached: {ex.Message}");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return NewsletterResult.Failed($"{Name} did not answer in time.");
        }
    }

    protected abstract Task<NewsletterResult> SubscribeCoreAsync(
        MarketingConnectionOptions connection,
        NewsletterSubscription subscription,
        CancellationToken cancellationToken);

    protected HttpClient Client() => _http.CreateClient(HttpClientName);

    /// <summary>Sends a request; throws <see cref="MarketingApiException"/> on a non-success status.</summary>
    protected async Task<JsonNode?> SendAsync(
        HttpMethod method,
        string url,
        object? body,
        Action<HttpRequestHeaders> headers,
        CancellationToken cancellationToken,
        string mediaType = "application/json")
    {
        using HttpRequestMessage request = new(method, url);
        headers(request.Headers);
        request.Headers.Accept.ParseAdd(mediaType);
        if (body is not null)
        {
            string payload = body as string ?? JsonSerializer.Serialize(body, Json);
            request.Content = new StringContent(payload, Encoding.UTF8);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        }

        using HttpResponseMessage response = await Client().SendAsync(request, cancellationToken).ConfigureAwait(false);
        string text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new MarketingApiException(response.StatusCode, text);
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    protected static bool Has(string? value) => !string.IsNullOrWhiteSpace(value);

    /// <summary>"jane@example.com" → "j***@example.com", for logs.</summary>
    public static string Mask(string email)
    {
        int at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 0 ? "***" : email[0] + "***" + email[at..];
    }

    protected static IReadOnlyList<NewsletterList> Lists(JsonNode? root, string arrayName, string id = "id", string name = "name")
    {
        if (root?[arrayName] is not JsonArray items)
        {
            return [];
        }

        return items
            .OfType<JsonObject>()
            .Select(o => new NewsletterList(o[id]?.ToString() ?? string.Empty, o[name]?.ToString() ?? string.Empty))
            .Where(l => l.Id.Length > 0)
            .OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
