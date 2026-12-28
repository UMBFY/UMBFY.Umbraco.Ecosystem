using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing.Providers;

/// <summary>
/// Mailchimp Marketing API v3. Upserts the member (<c>PUT /lists/{id}/members/{hash}</c>) so a repeat
/// signup never fails, sends Mailchimp's own confirmation email for double opt-in (<c>pending</c>), and
/// re-confirms people who unsubscribed earlier instead of silently re-subscribing them.
/// </summary>
public sealed partial class MailchimpProvider : NewsletterProviderBase
{
    public MailchimpProvider(IHttpClientFactory http)
        : base(http)
    {
    }

    public override string Id => "mailchimp";

    public override string Name => "Mailchimp";

    public override string ListLabel => "Audience";

    public override string? Validate(MarketingConnectionOptions connection) =>
        DataCenter(connection.ApiKey) is null ? "ApiKey must be a Mailchimp API key ending in the data center, e.g. …-us21." : null;

    public override DoubleOptInSupport DoubleOptIn(MarketingConnectionOptions connection) => DoubleOptInSupport.OnRequest;

    public override async Task<IReadOnlyList<NewsletterList>> GetListsAsync(MarketingConnectionOptions connection, CancellationToken cancellationToken)
    {
        if (Validate(connection) is not null)
        {
            return [];
        }

        JsonNode? root = await SendAsync(HttpMethod.Get, Base(connection) + "lists?count=100&fields=lists.id,lists.name", null, h => Auth(h, connection), cancellationToken)
            .ConfigureAwait(false);
        return Lists(root, "lists");
    }

    protected override async Task<NewsletterResult> SubscribeCoreAsync(
        MarketingConnectionOptions connection,
        NewsletterSubscription s,
        CancellationToken cancellationToken)
    {
        string member = Base(connection) + "lists/" + Uri.EscapeDataString(s.ListId) + "/members/" + SubscriberHash(s.Email);
        JsonObject mergeFields = [];
        if (Has(s.FirstName))
        {
            mergeFields["FNAME"] = s.FirstName;
        }

        if (Has(s.LastName))
        {
            mergeFields["LNAME"] = s.LastName;
        }

        JsonObject body = new()
        {
            ["email_address"] = s.Email,
            ["status_if_new"] = s.DoubleOptIn ? "pending" : "subscribed",
        };
        if (mergeFields.Count > 0)
        {
            body["merge_fields"] = mergeFields;
        }

        if (Has(s.IpAddress))
        {
            body["ip_signup"] = s.IpAddress;
        }

        JsonNode? result;
        try
        {
            result = await SendAsync(HttpMethod.Put, member, body.ToJsonString(), h => Auth(h, connection), cancellationToken).ConfigureAwait(false);
        }
        catch (MarketingApiException ex) when (ex.Status == HttpStatusCode.BadRequest && ex.Body.Contains("merge fields", StringComparison.OrdinalIgnoreCase))
        {
            // The audience has no FNAME/LNAME (or makes other fields required): keep the subscriber, drop the names.
            body.Remove("merge_fields");
            result = await SendAsync(HttpMethod.Put, member, body.ToJsonString(), h => Auth(h, connection), cancellationToken).ConfigureAwait(false);
        }
        catch (MarketingApiException ex) when (ex.Status == HttpStatusCode.BadRequest && IsPermanent(ex.Body))
        {
            return NewsletterResult.Rejected(ex.Summary);
        }

        string status = result?["status"]?.ToString() ?? "unknown";
        if (status == "cleaned")
        {
            return NewsletterResult.Rejected("Mailchimp marked this address as undeliverable (cleaned).");
        }

        if (status == "unsubscribed")
        {
            // They asked to join again: Mailchimp requires a fresh confirmation for previously unsubscribed people.
            await SendAsync(HttpMethod.Patch, member, new JsonObject { ["status"] = "pending" }.ToJsonString(), h => Auth(h, connection), cancellationToken)
                .ConfigureAwait(false);
            status = "pending (re-subscribe)";
        }

        if (s.Tags.Count > 0)
        {
            JsonArray tags = new(s.Tags.Select(t => (JsonNode)new JsonObject { ["name"] = t, ["status"] = "active" }).ToArray());
            try
            {
                await SendAsync(HttpMethod.Post, member + "/tags", new JsonObject { ["tags"] = tags }.ToJsonString(), h => Auth(h, connection), cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (MarketingApiException ex)
            {
                return NewsletterResult.Delivered($"{status}; tags not added ({ex.Summary})");
            }
        }

        return NewsletterResult.Delivered(status);
    }

    internal static string? DataCenter(string? apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return null;
        }

        int dash = apiKey.LastIndexOf('-');
        string dc = dash < 0 ? string.Empty : apiKey[(dash + 1)..].Trim();
        return DataCenterPattern().IsMatch(dc) ? dc : null;
    }

    /// <summary>Mailchimp identifies members by the MD5 of the lower-cased address.</summary>
    internal static string SubscriberHash(string email) =>
        Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant())));

    private static bool IsPermanent(string body) =>
        body.Contains("Compliance State", StringComparison.OrdinalIgnoreCase) ||
        body.Contains("Forgotten Email", StringComparison.OrdinalIgnoreCase) ||
        body.Contains("looks fake or invalid", StringComparison.OrdinalIgnoreCase) ||
        body.Contains("Invalid Resource", StringComparison.OrdinalIgnoreCase);

    private static string Base(MarketingConnectionOptions c) => $"https://{DataCenter(c.ApiKey)}.api.mailchimp.com/3.0/";

    private static void Auth(HttpRequestHeaders headers, MarketingConnectionOptions c) =>
        headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes("umbfy:" + c.ApiKey!.Trim())));

    [GeneratedRegex("^[a-z]{2,4}[0-9]{1,3}$")]
    private static partial Regex DataCenterPattern();
}
