using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing.Providers;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class MarketingProvidersTests
{
    private static NewsletterSubscription Signup(string list = "abc123", bool doubleOptIn = false, string[]? tags = null, Dictionary<string, string>? utm = null) => new(
        "Jane.Doe@Example.com",
        "Jane",
        "Doe",
        list,
        doubleOptIn,
        tags ?? [],
        "https://site.test/news/",
        "News",
        "Yes, send me news",
        new DateTimeOffset(2026, 10, 10, 12, 0, 0, TimeSpan.Zero),
        utm ?? new Dictionary<string, string>(),
        "203.0.113.7");

    [Fact]
    public async Task Mailchimp_UpsertsMemberByHash_WithPendingForDoubleOptIn_AndAddsTags()
    {
        FakeHttp http = new(_ => Ok("""{"status":"pending"}"""));
        MailchimpProvider provider = new(http);
        MarketingConnectionOptions c = new() { Provider = "mailchimp", ApiKey = "abcdef0123456789-us21" };

        NewsletterResult result = await provider.SubscribeAsync(c, Signup(doubleOptIn: true, tags: ["website"]), default);

        Assert.Equal(NewsletterOutcome.Delivered, result.Outcome);
        Assert.Equal(2, http.Requests.Count);
        Recorded put = http.Requests[0];
        Assert.Equal(HttpMethod.Put, put.Method);
        Assert.Equal("https://us21.api.mailchimp.com/3.0/lists/abc123/members/" + MailchimpProvider.SubscriberHash("jane.doe@example.com"), put.Url);
        Assert.StartsWith("Basic ", put.Authorization, StringComparison.Ordinal);
        JsonNode body = JsonNode.Parse(put.Body!)!;
        Assert.Equal("pending", body["status_if_new"]!.ToString());
        Assert.Equal("Jane", body["merge_fields"]!["FNAME"]!.ToString());
        Assert.EndsWith("/tags", http.Requests[1].Url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mailchimp_ReconfirmsUnsubscribed_RejectsCleaned_AndRetriesWithoutUnknownMergeFields()
    {
        FakeHttp resubscribe = new(r => r.Method == HttpMethod.Put ? Ok("""{"status":"unsubscribed"}""") : Ok("{}"));
        NewsletterResult again = await new MailchimpProvider(resubscribe).SubscribeAsync(Mc(), Signup(), default);
        Assert.Equal(NewsletterOutcome.Delivered, again.Outcome);
        Assert.Equal(HttpMethod.Patch, resubscribe.Requests[1].Method);
        Assert.Contains("\"pending\"", resubscribe.Requests[1].Body, StringComparison.Ordinal);

        NewsletterResult cleaned = await new MailchimpProvider(new FakeHttp(_ => Ok("""{"status":"cleaned"}"""))).SubscribeAsync(Mc(), Signup(), default);
        Assert.Equal(NewsletterOutcome.Rejected, cleaned.Outcome);

        int calls = 0;
        FakeHttp mergeFields = new(_ => ++calls == 1
            ? Status(HttpStatusCode.BadRequest, """{"title":"Invalid Resource","detail":"Your merge fields were invalid."}""")
            : Ok("""{"status":"subscribed"}"""));
        NewsletterResult retried = await new MailchimpProvider(mergeFields).SubscribeAsync(Mc(), Signup(), default);
        Assert.Equal(NewsletterOutcome.Delivered, retried.Outcome);
        Assert.DoesNotContain("merge_fields", mergeFields.Requests[1].Body, StringComparison.Ordinal);

        NewsletterResult compliance = await new MailchimpProvider(new FakeHttp(_ => Status(HttpStatusCode.BadRequest, """{"title":"Member In Compliance State"}""")))
            .SubscribeAsync(Mc(), Signup(), default);
        Assert.Equal(NewsletterOutcome.Rejected, compliance.Outcome);
    }

    [Fact]
    public async Task Mailchimp_ValidatesKey_AndMapsAuthErrorsToFailed()
    {
        MailchimpProvider provider = new(new FakeHttp(_ => Status(HttpStatusCode.Unauthorized, """{"title":"API Key Invalid"}""")));
        Assert.NotNull(provider.Validate(new MarketingConnectionOptions { ApiKey = "no-datacenter-here!" }));
        Assert.Null(provider.Validate(Mc()));

        NewsletterResult notConfigured = await provider.SubscribeAsync(new MarketingConnectionOptions(), Signup(), default);
        Assert.Equal(NewsletterOutcome.Failed, notConfigured.Outcome);

        NewsletterResult unauthorized = await provider.SubscribeAsync(Mc(), Signup(), default);
        Assert.Equal(NewsletterOutcome.Failed, unauthorized.Outcome);
        Assert.Contains("API key", unauthorized.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain("abcdef", unauthorized.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Brevo_SingleOptInCreatesContact_DoubleOptInNeedsTemplate()
    {
        FakeHttp http = new(_ => Status(HttpStatusCode.Created, """{"id":1}"""));
        BrevoProvider provider = new(http);
        MarketingConnectionOptions c = new() { Provider = "brevo", ApiKey = "xkeysib-1" };

        Assert.Equal(NewsletterOutcome.Delivered, (await provider.SubscribeAsync(c, Signup(list: "7"), default)).Outcome);
        Assert.Equal("https://api.brevo.com/v3/contacts", http.Requests[0].Url);
        Assert.Equal("xkeysib-1", http.Requests[0].Headers["api-key"]);
        JsonNode body = JsonNode.Parse(http.Requests[0].Body!)!;
        Assert.Equal(7, (int)body["listIds"]![0]!);
        Assert.True((bool)body["updateEnabled"]!);

        Assert.Equal(DoubleOptInSupport.None, provider.DoubleOptIn(c));
        Assert.Equal(NewsletterOutcome.Failed, (await provider.SubscribeAsync(c, Signup(list: "7", doubleOptIn: true), default)).Outcome);

        c.DoubleOptInTemplateId = "12";
        Assert.Equal(DoubleOptInSupport.OnRequest, provider.DoubleOptIn(c));
        Assert.Equal(NewsletterOutcome.Delivered, (await provider.SubscribeAsync(c, Signup(list: "7", doubleOptIn: true), default)).Outcome);
        Assert.EndsWith("contacts/doubleOptinConfirmation", http.Requests[^1].Url, StringComparison.Ordinal);
        Assert.Equal(12, (int)JsonNode.Parse(http.Requests[^1].Body!)!["templateId"]!);

        Assert.Equal(NewsletterOutcome.Failed, (await provider.SubscribeAsync(c, Signup(list: "not-a-number"), default)).Outcome);
    }

    [Fact]
    public async Task HubSpot_SubmitsTheForm_SecureWithToken_WithCampaignTagsInPageUri()
    {
        FakeHttp http = new(_ => Ok("""{"inlineMessage":"Thanks"}"""));
        HubSpotProvider provider = new(http);
        string form = "0b2b4f8e-1a2b-4c3d-8e9f-0123456789ab";
        MarketingConnectionOptions open = new() { Provider = "hubspot", PortalId = "1234567" };

        NewsletterResult result = await provider.SubscribeAsync(open, Signup(list: form, utm: new() { ["utm_source"] = "google", ["utm_campaign"] = "spring sale" }), default);
        Assert.Equal(NewsletterOutcome.Delivered, result.Outcome);
        Assert.Equal($"https://api.hsforms.com/submissions/v3/integration/submit/1234567/{form}", http.Requests[0].Url);
        Assert.Null(http.Requests[0].Authorization);
        JsonNode body = JsonNode.Parse(http.Requests[0].Body!)!;
        Assert.Equal("email", body["fields"]![0]!["name"]!.ToString());
        Assert.Contains("utm_campaign=spring%20sale", body["context"]!["pageUri"]!.ToString(), StringComparison.Ordinal);

        MarketingConnectionOptions secure = new() { Provider = "hubspot", PortalId = "1234567", ApiKey = "pat-na1-x" };
        await provider.SubscribeAsync(secure, Signup(list: form), default);
        Assert.Contains("/secure/submit/", http.Requests[^1].Url, StringComparison.Ordinal);
        Assert.Equal("Bearer pat-na1-x", http.Requests[^1].Authorization);

        Assert.Equal(NewsletterOutcome.Failed, (await provider.SubscribeAsync(open, Signup(list: "not-a-guid"), default)).Outcome);
        Assert.NotNull(provider.Validate(new MarketingConnectionOptions { PortalId = "abc" }));
    }

    [Fact]
    public async Task Klaviyo_SavesNamesThenSubscribesToList_WithRevisionHeader()
    {
        FakeHttp http = new(_ => Status(HttpStatusCode.Accepted, string.Empty));
        KlaviyoProvider provider = new(http);
        MarketingConnectionOptions c = new() { Provider = "klaviyo", ApiKey = "pk_live_1" };

        NewsletterResult result = await provider.SubscribeAsync(c, Signup(list: "XyZ12"), default);
        Assert.Equal(NewsletterOutcome.Delivered, result.Outcome);
        Assert.Equal("https://a.klaviyo.com/api/profile-import/", http.Requests[0].Url);
        Assert.Equal("https://a.klaviyo.com/api/profile-subscription-bulk-create-jobs/", http.Requests[1].Url);
        Assert.Equal("Klaviyo-API-Key pk_live_1", http.Requests[1].Authorization);
        Assert.Equal("2024-10-15", http.Requests[1].Headers["revision"]);
        JsonNode job = JsonNode.Parse(http.Requests[1].Body!)!;
        Assert.Equal("XyZ12", job["data"]!["relationships"]!["list"]!["data"]!["id"]!.ToString());
        Assert.Equal("SUBSCRIBED", job["data"]!["attributes"]!["profiles"]!["data"]![0]!["attributes"]!["subscriptions"]!["email"]!["marketing"]!["consent"]!.ToString());
        Assert.NotNull(provider.Validate(new MarketingConnectionOptions { ApiKey = "public-site-id" }));
    }

    [Fact]
    public async Task Kit_ActiveCampaign_MailerLite_UseTheirOwnApis()
    {
        FakeHttp kit = new(_ => Ok("""{"subscriber":{"id":1}}"""));
        Assert.Equal(NewsletterOutcome.Delivered, (await new KitProvider(kit).SubscribeAsync(new() { Provider = "kit", ApiKey = "k" }, Signup(list: "42"), default)).Outcome);
        Assert.Equal("https://api.kit.com/v4/subscribers", kit.Requests[0].Url);
        Assert.Equal("https://api.kit.com/v4/forms/42/subscribers", kit.Requests[1].Url);
        Assert.Equal("k", kit.Requests[0].Headers["X-Kit-Api-Key"]);

        FakeHttp ac = new(r => r.Url.EndsWith("contact/sync", StringComparison.Ordinal) ? Ok("""{"contact":{"id":"99"}}""") : Ok("{}"));
        MarketingConnectionOptions acConnection = new() { Provider = "activecampaign", ApiKey = "t", Url = "https://acme.api-us1.com/whatever" };
        Assert.Equal(NewsletterOutcome.Delivered, (await new ActiveCampaignProvider(ac).SubscribeAsync(acConnection, Signup(list: "3"), default)).Outcome);
        Assert.Equal("https://acme.api-us1.com/api/3/contact/sync", ac.Requests[0].Url);
        Assert.Contains("\"contact\":\"99\"", ac.Requests[1].Body, StringComparison.Ordinal);
        Assert.NotNull(new ActiveCampaignProvider(ac).Validate(new() { ApiKey = "t", Url = "http://acme.api-us1.com" }));

        FakeHttp ml = new(_ => Ok("""{"data":{"id":"1"}}"""));
        Assert.Equal(NewsletterOutcome.Delivered, (await new MailerLiteProvider(ml).SubscribeAsync(new() { Provider = "mailerlite", ApiKey = "m" }, Signup(list: "g1"), default)).Outcome);
        Assert.Equal("https://connect.mailerlite.com/api/subscribers", ml.Requests[0].Url);
        Assert.Equal("Bearer m", ml.Requests[0].Authorization);
        Assert.Equal("g1", JsonNode.Parse(ml.Requests[0].Body!)!["groups"]![0]!.ToString());
    }

    [Fact]
    public async Task Webhook_SignsTheBody_AndOnlyAllowsHttps()
    {
        FakeHttp http = new(_ => Ok(string.Empty));
        WebhookProvider provider = new(http);
        MarketingConnectionOptions c = new() { Provider = "webhook", Url = "https://hooks.example.com/abc", Secret = "s3cret" };

        Assert.Equal(NewsletterOutcome.Delivered, (await provider.SubscribeAsync(c, Signup(utm: new() { ["utm_source"] = "x" }), default)).Outcome);
        Recorded r = http.Requests[0];
        string expected = "sha256=" + WebhookProvider.Sign("s3cret", r.Headers["X-Umbfy-Timestamp"], r.Body!);
        Assert.Equal(expected, r.Headers["X-Umbfy-Signature"]);
        Assert.Equal("x", JsonNode.Parse(r.Body!)!["attribution"]!["utm_source"]!.ToString());

        Assert.NotNull(provider.Validate(new() { Url = "http://hooks.example.com" }));
        Assert.Null(provider.Validate(new() { Url = "http://localhost:5678/hook" }));
    }

    [Fact]
    public async Task Lists_AreReadAndSorted_TransportErrorsAreFailures()
    {
        FakeHttp http = new(_ => Ok("""{"lists":[{"id":"b","name":"Zeta"},{"id":"a","name":"Alpha"}]}"""));
        IReadOnlyList<NewsletterList> lists = await new MailchimpProvider(http).GetListsAsync(Mc(), default);
        Assert.Equal(["Alpha", "Zeta"], lists.Select(l => l.Name));

        FakeHttp down = new(_ => throw new HttpRequestException("connection refused"));
        Assert.Equal(NewsletterOutcome.Failed, (await new MailerLiteProvider(down).SubscribeAsync(new() { ApiKey = "m" }, Signup(), default)).Outcome);
    }

    [Fact]
    public void Connections_ComeFromConfiguration_WithProblemsExplained()
    {
        StarterKitOptions options = new();
        options.Marketing.Connections["news"] = new MarketingConnectionOptions { Provider = "Mailchimp", ApiKey = "k-us5", DisplayName = "Newsletter" };
        options.Marketing.Connections["broken"] = new MarketingConnectionOptions { Provider = "brevo" };
        options.Marketing.Connections["typo"] = new MarketingConnectionOptions { Provider = "mailchump" };
        FakeHttp http = new(_ => Ok("{}"));
        MarketingConnections connections = new(new StaticMonitor(options), [new MailchimpProvider(http), new BrevoProvider(http)]);

        Assert.Equal(["broken", "Newsletter", "typo"], connections.All.Select(c => c.DisplayName));
        Assert.True(connections.Find("NEWS")!.IsUsable);
        Assert.Contains("ApiKey", connections.Find("broken")!.Problem, StringComparison.Ordinal);
        Assert.Contains("Unknown Provider", connections.Find("typo")!.Problem, StringComparison.Ordinal);
        Assert.Null(connections.Find("missing"));
        Assert.Equal("j***@example.com", NewsletterProviderBase.Mask("jane@example.com"));

        NewsletterTargetValue inline = new()
        {
            Provider = "mailchimp",
            ApiKey = "abcdef0123456789-us21",
            ListId = "aud-1",
            Connection = "mailchimp",
        };
        MarketingConnection? fromContent = connections.Resolve(inline);
        Assert.NotNull(fromContent);
        Assert.True(fromContent!.IsUsable);
        Assert.Equal("mailchimp", fromContent.Options.Provider);
    }

    private static MarketingConnectionOptions Mc() => new() { Provider = "mailchimp", ApiKey = "abcdef0123456789-us21" };

    private static HttpResponseMessage Ok(string json) => Status(HttpStatusCode.OK, json);

    private static HttpResponseMessage Status(HttpStatusCode code, string json) =>
        new(code) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    internal sealed record Recorded(HttpMethod Method, string Url, string? Authorization, Dictionary<string, string> Headers, string? Body);

    /// <summary>IHttpClientFactory whose clients record requests and answer from a script.</summary>
    internal sealed class FakeHttp : IHttpClientFactory
    {
        private readonly Func<Recorded, HttpResponseMessage> _respond;

        public FakeHttp(Func<Recorded, HttpResponseMessage> respond) => _respond = respond;

        public List<Recorded> Requests { get; } = [];

        public HttpClient CreateClient(string name) => new(new Handler(this));

        private sealed class Handler(FakeHttp owner) : HttpMessageHandler
        {
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Dictionary<string, string> headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
                string? body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
                Recorded recorded = new(request.Method, request.RequestUri!.ToString(), request.Headers.Authorization?.ToString() ?? headers.GetValueOrDefault("Authorization"), headers, body);
                owner.Requests.Add(recorded);
                return owner._respond(recorded);
            }
        }
    }

    private sealed class StaticMonitor(StarterKitOptions value) : IOptionsMonitor<StarterKitOptions>
    {
        public StarterKitOptions CurrentValue => value;

        public StarterKitOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<StarterKitOptions, string?> listener) => null;
    }
}
