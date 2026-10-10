using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing.Providers;

/// <summary>
/// Brevo (Sendinblue) API v3. Single opt-in creates or updates the contact; double opt-in uses
/// Brevo's confirmation flow, which needs the confirmation email template id on the connection.
/// </summary>
public sealed class BrevoProvider : NewsletterProviderBase
{
    private const string Base = "https://api.brevo.com/v3/";

    public BrevoProvider(IHttpClientFactory http)
        : base(http)
    {
    }

    public override string Id => "brevo";

    public override string Name => "Brevo";

    public override string ListLabel => "List";

    public override string? Validate(MarketingConnectionOptions connection)
    {
        if (!Has(connection.ApiKey))
        {
            return "ApiKey is required (Brevo › SMTP & API › API keys).";
        }

        return Has(connection.DoubleOptInTemplateId) && !int.TryParse(connection.DoubleOptInTemplateId, NumberStyles.None, CultureInfo.InvariantCulture, out _)
            ? "DoubleOptInTemplateId must be the number of a Brevo template."
            : null;
    }

    public override DoubleOptInSupport DoubleOptIn(MarketingConnectionOptions connection) =>
        Has(connection.DoubleOptInTemplateId) ? DoubleOptInSupport.OnRequest : DoubleOptInSupport.None;

    public override async Task<IReadOnlyList<NewsletterList>> GetListsAsync(MarketingConnectionOptions connection, CancellationToken cancellationToken)
    {
        if (Validate(connection) is not null)
        {
            return [];
        }

        JsonNode? root = await SendAsync(HttpMethod.Get, Base + "contacts/lists?limit=50&offset=0", null, h => h.Add("api-key", connection.ApiKey!.Trim()), cancellationToken)
            .ConfigureAwait(false);
        return Lists(root, "lists");
    }

    protected override async Task<NewsletterResult> SubscribeCoreAsync(
        MarketingConnectionOptions connection,
        NewsletterSubscription s,
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(s.ListId, NumberStyles.None, CultureInfo.InvariantCulture, out int listId))
        {
            return NewsletterResult.Failed("Brevo list ids are numbers; check the list chosen in Website Settings › Marketing.");
        }

        JsonObject attributes = [];
        if (Has(s.FirstName))
        {
            attributes["FIRSTNAME"] = s.FirstName;
        }

        if (Has(s.LastName))
        {
            attributes["LASTNAME"] = s.LastName;
        }

        try
        {
            if (s.DoubleOptIn)
            {
                if (!int.TryParse(connection.DoubleOptInTemplateId, NumberStyles.None, CultureInfo.InvariantCulture, out int templateId))
                {
                    return NewsletterResult.Failed("Double opt-in is on, but the Brevo connection has no DoubleOptInTemplateId.");
                }

                JsonObject doi = new()
                {
                    ["email"] = s.Email,
                    ["includeListIds"] = new JsonArray(listId),
                    ["templateId"] = templateId,
                    ["redirectionUrl"] = Has(s.SourceUrl) ? s.SourceUrl : null,
                    ["attributes"] = attributes,
                };
                await SendAsync(HttpMethod.Post, Base + "contacts/doubleOptinConfirmation", doi.ToJsonString(), h => h.Add("api-key", connection.ApiKey!.Trim()), cancellationToken)
                    .ConfigureAwait(false);
                return NewsletterResult.Delivered("confirmation email sent");
            }

            JsonObject body = new()
            {
                ["email"] = s.Email,
                ["listIds"] = new JsonArray(listId),
                ["updateEnabled"] = true,
                ["attributes"] = attributes,
            };
            await SendAsync(HttpMethod.Post, Base + "contacts", body.ToJsonString(), h => h.Add("api-key", connection.ApiKey!.Trim()), cancellationToken)
                .ConfigureAwait(false);
            return NewsletterResult.Delivered("subscribed");
        }
        catch (MarketingApiException ex) when (ex.Status == HttpStatusCode.BadRequest && ex.Body.Contains("invalid", StringComparison.OrdinalIgnoreCase) && ex.Body.Contains("email", StringComparison.OrdinalIgnoreCase))
        {
            return NewsletterResult.Rejected(ex.Summary);
        }
    }
}
