using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing.Providers;

/// <summary>ActiveCampaign API v3: syncs the contact, then subscribes it to the list.</summary>
public sealed class ActiveCampaignProvider : NewsletterProviderBase
{
    public ActiveCampaignProvider(IHttpClientFactory http)
        : base(http)
    {
    }

    public override string Id => "activecampaign";

    public override string Name => "ActiveCampaign";

    public override string ListLabel => "List";

    public override string? Validate(MarketingConnectionOptions connection)
    {
        if (!Has(connection.ApiKey))
        {
            return "ApiKey is required (ActiveCampaign › Settings › Developer).";
        }

        return ApiBase(connection) is null ? "Url must be your ActiveCampaign API URL, e.g. https://youraccount.api-us1.com." : null;
    }

    public override async Task<IReadOnlyList<NewsletterList>> GetListsAsync(MarketingConnectionOptions connection, CancellationToken cancellationToken)
    {
        if (Validate(connection) is not null)
        {
            return [];
        }

        JsonNode? root = await SendAsync(HttpMethod.Get, ApiBase(connection) + "lists?limit=100", null, h => h.Add("Api-Token", connection.ApiKey!.Trim()), cancellationToken)
            .ConfigureAwait(false);
        return Lists(root, "lists");
    }

    protected override async Task<NewsletterResult> SubscribeCoreAsync(
        MarketingConnectionOptions connection,
        NewsletterSubscription s,
        CancellationToken cancellationToken)
    {
        if (!long.TryParse(s.ListId, out _))
        {
            return NewsletterResult.Failed("ActiveCampaign list ids are numbers; check the list chosen in Website Settings › Marketing.");
        }

        string api = ApiBase(connection)!;
        JsonObject contact = new() { ["email"] = s.Email };
        if (Has(s.FirstName))
        {
            contact["firstName"] = s.FirstName;
        }

        if (Has(s.LastName))
        {
            contact["lastName"] = s.LastName;
        }

        JsonNode? synced = await SendAsync(HttpMethod.Post, api + "contact/sync", new JsonObject { ["contact"] = contact }.ToJsonString(), h => h.Add("Api-Token", connection.ApiKey!.Trim()), cancellationToken)
            .ConfigureAwait(false);
        string? contactId = synced?["contact"]?["id"]?.ToString();
        if (string.IsNullOrEmpty(contactId))
        {
            return NewsletterResult.Failed("ActiveCampaign did not return the contact id.");
        }

        JsonObject membership = new()
        {
            ["contactList"] = new JsonObject { ["list"] = s.ListId, ["contact"] = contactId, ["status"] = 1 },
        };
        await SendAsync(HttpMethod.Post, api + "contactLists", membership.ToJsonString(), h => h.Add("Api-Token", connection.ApiKey!.Trim()), cancellationToken)
            .ConfigureAwait(false);
        return NewsletterResult.Delivered("subscribed");
    }

    /// <summary>Only https URLs on the account's own host; the API path is fixed.</summary>
    internal static string? ApiBase(MarketingConnectionOptions connection) =>
        Uri.TryCreate(connection.Url?.Trim(), UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Contains('.', StringComparison.Ordinal)
            ? $"https://{uri.Host}/api/3/"
            : null;
}
