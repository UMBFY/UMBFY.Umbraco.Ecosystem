using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing.Providers;

/// <summary>
/// Kit (formerly ConvertKit) API v4: creates or updates the subscriber, then adds them to a form.
/// The form's own settings decide whether Kit sends a confirmation ("incentive") email.
/// </summary>
public sealed class KitProvider : NewsletterProviderBase
{
    private const string Base = "https://api.kit.com/v4/";

    public KitProvider(IHttpClientFactory http)
        : base(http)
    {
    }

    public override string Id => "kit";

    public override string Name => "Kit (ConvertKit)";

    public override string ListLabel => "Form";

    public override string? Validate(MarketingConnectionOptions connection) =>
        Has(connection.ApiKey) ? null : "ApiKey is required (Kit › Settings › Developer › API keys, v4).";

    public override DoubleOptInSupport DoubleOptIn(MarketingConnectionOptions connection) => DoubleOptInSupport.ToolSettings;

    public override async Task<IReadOnlyList<NewsletterList>> GetListsAsync(MarketingConnectionOptions connection, CancellationToken cancellationToken)
    {
        if (Validate(connection) is not null)
        {
            return [];
        }

        JsonNode? root = await SendAsync(HttpMethod.Get, Base + "forms?status=active&per_page=500", null, h => h.Add("X-Kit-Api-Key", connection.ApiKey!.Trim()), cancellationToken)
            .ConfigureAwait(false);
        return Lists(root, "forms");
    }

    protected override async Task<NewsletterResult> SubscribeCoreAsync(
        MarketingConnectionOptions connection,
        NewsletterSubscription s,
        CancellationToken cancellationToken)
    {
        if (!long.TryParse(s.ListId, out _))
        {
            return NewsletterResult.Failed("Kit form ids are numbers; check the form chosen in Website Settings › Marketing.");
        }

        JsonObject subscriber = new() { ["email_address"] = s.Email };
        if (Has(s.FirstName))
        {
            subscriber["first_name"] = s.FirstName;
        }

        await SendAsync(HttpMethod.Post, Base + "subscribers", subscriber.ToJsonString(), h => h.Add("X-Kit-Api-Key", connection.ApiKey!.Trim()), cancellationToken)
            .ConfigureAwait(false);
        JsonObject toForm = new() { ["email_address"] = s.Email };
        if (Has(s.SourceUrl))
        {
            toForm["referrer"] = HubSpotProvider.WithAttribution(s.SourceUrl!, s.Attribution);
        }

        await SendAsync(HttpMethod.Post, Base + "forms/" + s.ListId + "/subscribers", toForm.ToJsonString(), h => h.Add("X-Kit-Api-Key", connection.ApiKey!.Trim()), cancellationToken)
            .ConfigureAwait(false);
        return NewsletterResult.Delivered("added to form");
    }
}
