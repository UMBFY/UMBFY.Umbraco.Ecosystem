using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing.Providers;

/// <summary>
/// Posts each signup as JSON to a URL (Zapier, Make, n8n, Power Automate, your own CRM). With a
/// <see cref="MarketingConnectionOptions.Secret"/>, every request carries
/// <c>X-Umbfy-Signature: sha256=HMAC(secret, timestamp + "." + body)</c> and <c>X-Umbfy-Timestamp</c>.
/// </summary>
public sealed class WebhookProvider : NewsletterProviderBase
{
    public WebhookProvider(IHttpClientFactory http)
        : base(http)
    {
    }

    public override string Id => "webhook";

    public override string Name => "Webhook (Zapier, Make, n8n…)";

    public override string ListLabel => "List name";

    public override string? Validate(MarketingConnectionOptions connection) =>
        Uri.TryCreate(connection.Url?.Trim(), UriKind.Absolute, out Uri? uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            ? null
            : "Url must be an https address.";

    public override Task<IReadOnlyList<NewsletterList>> GetListsAsync(MarketingConnectionOptions connection, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<NewsletterList>>([]);

    protected override async Task<NewsletterResult> SubscribeCoreAsync(
        MarketingConnectionOptions connection,
        NewsletterSubscription s,
        CancellationToken cancellationToken)
    {
        string body = Payload(s).ToJsonString();
        string timestamp = s.ConsentAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        await SendAsync(
                HttpMethod.Post,
                connection.Url!.Trim(),
                body,
                h =>
                {
                    h.Add("X-Umbfy-Event", "newsletter.subscribe");
                    h.Add("X-Umbfy-Timestamp", timestamp);
                    if (Has(connection.Secret))
                    {
                        h.Add("X-Umbfy-Signature", "sha256=" + Sign(connection.Secret!, timestamp, body));
                    }
                },
                cancellationToken)
            .ConfigureAwait(false);
        return NewsletterResult.Delivered("posted");
    }

    internal static JsonObject Payload(NewsletterSubscription s)
    {
        JsonObject attribution = [];
        foreach ((string key, string value) in s.Attribution)
        {
            attribution[key] = value;
        }

        return new JsonObject
        {
            ["event"] = "newsletter.subscribe",
            ["email"] = s.Email,
            ["firstName"] = s.FirstName,
            ["lastName"] = s.LastName,
            ["list"] = s.ListId,
            ["doubleOptIn"] = s.DoubleOptIn,
            ["tags"] = new JsonArray(s.Tags.Select(t => (JsonNode?)t).ToArray()),
            ["source"] = new JsonObject { ["url"] = s.SourceUrl, ["name"] = s.SourceName },
            ["consent"] = new JsonObject { ["text"] = s.ConsentText, ["at"] = s.ConsentAt.ToString("O", CultureInfo.InvariantCulture) },
            ["attribution"] = attribution,
        };
    }

    public static string Sign(string secret, string timestamp, string body) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(timestamp + "." + body)));
}
