using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing.Providers;

/// <summary>
/// HubSpot via the Forms submission API: the signup is a submission of a HubSpot form, so HubSpot's own
/// subscription types, workflows, lifecycle stages and analytics (hutk cookie) all apply. With a private
/// app token the secure endpoint is used and editors can pick the form from a list.
/// </summary>
public sealed partial class HubSpotProvider : NewsletterProviderBase
{
    public HubSpotProvider(IHttpClientFactory http)
        : base(http)
    {
    }

    public override string Id => "hubspot";

    public override string Name => "HubSpot";

    public override string ListLabel => "Form";

    public override string? Validate(MarketingConnectionOptions connection) =>
        connection.PortalId is { } portal && PortalPattern().IsMatch(portal.Trim())
            ? null
            : "PortalId is required (the number in HubSpot › Settings › Account details › Hub ID).";

    public override DoubleOptInSupport DoubleOptIn(MarketingConnectionOptions connection) => DoubleOptInSupport.ToolSettings;

    public override async Task<IReadOnlyList<NewsletterList>> GetListsAsync(MarketingConnectionOptions connection, CancellationToken cancellationToken)
    {
        if (Validate(connection) is not null || !Has(connection.ApiKey))
        {
            return [];
        }

        JsonNode? root = await SendAsync(
                HttpMethod.Get,
                "https://api.hubapi.com/marketing/v3/forms?limit=100",
                null,
                h => h.Authorization = new AuthenticationHeaderValue("Bearer", connection.ApiKey!.Trim()),
                cancellationToken)
            .ConfigureAwait(false);
        return Lists(root, "results");
    }

    protected override async Task<NewsletterResult> SubscribeCoreAsync(
        MarketingConnectionOptions connection,
        NewsletterSubscription s,
        CancellationToken cancellationToken)
    {
        if (!FormPattern().IsMatch(s.ListId))
        {
            return NewsletterResult.Failed("The HubSpot form id must be the form's GUID.");
        }

        JsonArray fields = [Field("email", s.Email)];
        if (Has(s.FirstName))
        {
            fields.Add(Field("firstname", s.FirstName!));
        }

        if (Has(s.LastName))
        {
            fields.Add(Field("lastname", s.LastName!));
        }

        // HubSpot's UTM contact properties are read-only: campaign tags travel in the page URL instead.
        JsonObject context = [];
        if (Has(s.SourceUrl))
        {
            context["pageUri"] = WithAttribution(s.SourceUrl!, s.Attribution);
        }

        if (Has(s.SourceName))
        {
            context["pageName"] = s.SourceName;
        }

        if (Has(s.TrackingToken))
        {
            context["hutk"] = s.TrackingToken;
        }

        if (Has(s.IpAddress))
        {
            context["ipAddress"] = s.IpAddress;
        }

        JsonObject body = new() { ["fields"] = fields, ["context"] = context, ["submittedAt"] = s.ConsentAt.ToUnixTimeMilliseconds().ToString(System.Globalization.CultureInfo.InvariantCulture) };
        string portal = connection.PortalId!.Trim();
        bool secure = Has(connection.ApiKey);
        string url = secure
            ? $"https://api.hsforms.com/submissions/v3/integration/secure/submit/{portal}/{s.ListId}"
            : $"https://api.hsforms.com/submissions/v3/integration/submit/{portal}/{s.ListId}";

        try
        {
            await SendAsync(
                    HttpMethod.Post,
                    url,
                    body.ToJsonString(),
                    h =>
                    {
                        if (secure)
                        {
                            h.Authorization = new AuthenticationHeaderValue("Bearer", connection.ApiKey!.Trim());
                        }
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            return NewsletterResult.Delivered("form submitted");
        }
        catch (MarketingApiException ex) when (ex.Status == HttpStatusCode.BadRequest && ex.Body.Contains("INVALID_EMAIL", StringComparison.Ordinal))
        {
            return NewsletterResult.Rejected(ex.Summary);
        }
    }

    /// <summary>Adds utm_* parameters to the page URL so HubSpot attributes the contact to the campaign.</summary>
    internal static string WithAttribution(string url, IReadOnlyDictionary<string, string> attribution)
    {
        if (attribution.Count == 0 || !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
        {
            return url;
        }

        string query = string.Join('&', attribution
            .Where(a => a.Key.StartsWith("utm_", StringComparison.Ordinal) && !uri.Query.Contains(a.Key + "=", StringComparison.Ordinal))
            .Select(a => a.Key + "=" + Uri.EscapeDataString(a.Value)));
        if (query.Length == 0)
        {
            return url;
        }

        UriBuilder builder = new(uri) { Query = uri.Query.Length > 1 ? uri.Query[1..] + "&" + query : query };
        return builder.Uri.AbsoluteUri;
    }

    private static JsonObject Field(string name, string value) => new() { ["objectTypeId"] = "0-1", ["name"] = name, ["value"] = value };

    [GeneratedRegex("^[0-9]{3,12}$")]
    private static partial Regex PortalPattern();

    [GeneratedRegex("^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$")]
    private static partial Regex FormPattern();
}
