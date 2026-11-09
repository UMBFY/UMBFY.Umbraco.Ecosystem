using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing.Providers;

/// <summary>
/// Klaviyo API (revision 2024-10-15). Names and campaign tags are saved on the profile, then the
/// profile is subscribed to the list with explicit email marketing consent. Whether Klaviyo sends a
/// confirmation email is the list's own opt-in setting.
/// </summary>
public sealed class KlaviyoProvider : NewsletterProviderBase
{
    private const string Base = "https://a.klaviyo.com/api/";
    private const string Revision = "2024-10-15";
    private const string MediaType = "application/vnd.api+json";

    public KlaviyoProvider(IHttpClientFactory http)
        : base(http)
    {
    }

    public override string Id => "klaviyo";

    public override string Name => "Klaviyo";

    public override string ListLabel => "List";

    public override string? Validate(MarketingConnectionOptions connection) =>
        connection.ApiKey is { } key && key.Trim().StartsWith("pk_", StringComparison.Ordinal)
            ? null
            : "ApiKey must be a Klaviyo private API key (pk_…) with lists and profiles write access.";

    public override DoubleOptInSupport DoubleOptIn(MarketingConnectionOptions connection) => DoubleOptInSupport.ToolSettings;

    public override async Task<IReadOnlyList<NewsletterList>> GetListsAsync(MarketingConnectionOptions connection, CancellationToken cancellationToken)
    {
        if (Validate(connection) is not null)
        {
            return [];
        }

        List<NewsletterList> lists = [];
        string? url = Base + "lists/?fields%5Blist%5D=name";
        for (int page = 0; page < 10 && url is not null; page++)
        {
            JsonNode? root = await SendAsync(HttpMethod.Get, url, null, h => Headers(h, connection), cancellationToken, MediaType).ConfigureAwait(false);
            foreach (JsonObject item in (root?["data"] as JsonArray ?? []).OfType<JsonObject>())
            {
                string id = item["id"]?.ToString() ?? string.Empty;
                if (id.Length > 0)
                {
                    lists.Add(new NewsletterList(id, item["attributes"]?["name"]?.ToString() ?? id));
                }
            }

            string? next = root?["links"]?["next"]?.ToString();
            url = next is not null && next.StartsWith(Base, StringComparison.Ordinal) ? next : null;
        }

        return lists.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    protected override async Task<NewsletterResult> SubscribeCoreAsync(
        MarketingConnectionOptions connection,
        NewsletterSubscription s,
        CancellationToken cancellationToken)
    {
        if (Has(s.FirstName) || Has(s.LastName) || s.Attribution.Count > 0)
        {
            JsonObject attributes = new() { ["email"] = s.Email };
            if (Has(s.FirstName))
            {
                attributes["first_name"] = s.FirstName;
            }

            if (Has(s.LastName))
            {
                attributes["last_name"] = s.LastName;
            }

            if (s.Attribution.Count > 0)
            {
                JsonObject properties = [];
                foreach ((string key, string value) in s.Attribution)
                {
                    properties[key] = value;
                }

                attributes["properties"] = properties;
            }

            JsonObject profile = new() { ["data"] = new JsonObject { ["type"] = "profile", ["attributes"] = attributes } };
            await SendAsync(HttpMethod.Post, Base + "profile-import/", profile.ToJsonString(), h => Headers(h, connection), cancellationToken, MediaType)
                .ConfigureAwait(false);
        }

        JsonObject job = new()
        {
            ["data"] = new JsonObject
            {
                ["type"] = "profile-subscription-bulk-create-job",
                ["attributes"] = new JsonObject
                {
                    ["custom_source"] = Has(s.SourceName) ? s.SourceName : "Website signup",
                    ["profiles"] = new JsonObject
                    {
                        ["data"] = new JsonArray(new JsonObject
                        {
                            ["type"] = "profile",
                            ["attributes"] = new JsonObject
                            {
                                ["email"] = s.Email,
                                ["subscriptions"] = new JsonObject
                                {
                                    ["email"] = new JsonObject { ["marketing"] = new JsonObject { ["consent"] = "SUBSCRIBED" } },
                                },
                            },
                        }),
                    },
                },
                ["relationships"] = new JsonObject
                {
                    ["list"] = new JsonObject { ["data"] = new JsonObject { ["type"] = "list", ["id"] = s.ListId } },
                },
            },
        };
        await SendAsync(HttpMethod.Post, Base + "profile-subscription-bulk-create-jobs/", job.ToJsonString(), h => Headers(h, connection), cancellationToken, MediaType)
            .ConfigureAwait(false);
        return NewsletterResult.Delivered("subscription accepted");
    }

    private static void Headers(System.Net.Http.Headers.HttpRequestHeaders h, MarketingConnectionOptions c)
    {
        h.TryAddWithoutValidation("Authorization", "Klaviyo-API-Key " + c.ApiKey!.Trim());
        h.Add("revision", Revision);
    }
}
