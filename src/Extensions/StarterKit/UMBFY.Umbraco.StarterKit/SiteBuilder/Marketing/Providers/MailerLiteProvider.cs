using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing.Providers;

/// <summary>
/// MailerLite (connect.mailerlite.com API). Creates or updates the subscriber in a group. People who
/// unsubscribed earlier are not re-subscribed (MailerLite keeps their status).
/// </summary>
public sealed class MailerLiteProvider : NewsletterProviderBase
{
    private const string Base = "https://connect.mailerlite.com/api/";

    public MailerLiteProvider(IHttpClientFactory http)
        : base(http)
    {
    }

    public override string Id => "mailerlite";

    public override string Name => "MailerLite";

    public override string ListLabel => "Group";

    public override string? Validate(MarketingConnectionOptions connection) =>
        Has(connection.ApiKey) ? null : "ApiKey is required (MailerLite › Integrations › API).";

    public override async Task<IReadOnlyList<NewsletterList>> GetListsAsync(MarketingConnectionOptions connection, CancellationToken cancellationToken)
    {
        if (Validate(connection) is not null)
        {
            return [];
        }

        JsonNode? root = await SendAsync(HttpMethod.Get, Base + "groups?limit=100", null, h => Auth(h, connection), cancellationToken).ConfigureAwait(false);
        return Lists(root, "data");
    }

    protected override async Task<NewsletterResult> SubscribeCoreAsync(
        MarketingConnectionOptions connection,
        NewsletterSubscription s,
        CancellationToken cancellationToken)
    {
        JsonObject fields = [];
        if (Has(s.FirstName))
        {
            fields["name"] = s.FirstName;
        }

        if (Has(s.LastName))
        {
            fields["last_name"] = s.LastName;
        }

        JsonObject body = new()
        {
            ["email"] = s.Email,
            ["groups"] = new JsonArray(s.ListId),
            ["fields"] = fields,
            ["opted_in_at"] = s.ConsentAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
        };
        if (Has(s.IpAddress))
        {
            body["optin_ip"] = s.IpAddress;
        }

        await SendAsync(HttpMethod.Post, Base + "subscribers", body.ToJsonString(), h => Auth(h, connection), cancellationToken).ConfigureAwait(false);
        return NewsletterResult.Delivered("subscribed");
    }

    private static void Auth(HttpRequestHeaders h, MarketingConnectionOptions c) =>
        h.Authorization = new AuthenticationHeaderValue("Bearer", c.ApiKey!.Trim());
}
