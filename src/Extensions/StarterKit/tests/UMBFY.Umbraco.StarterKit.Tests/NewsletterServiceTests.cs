using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class NewsletterServiceTests
{
    [Fact]
    public async Task Delivered_IsStoredAsDelivered_WithConsentRecord()
    {
        (NewsletterService service, MemoryStore store, ScriptedProvider provider) = Create(NewsletterResult.Delivered("subscribed"));

        NewsletterSubmitOutcome outcome = await service.SubscribeAsync(Request());

        Assert.Equal(NewsletterSubmitOutcome.Accepted, outcome);
        NewsletterSignup saved = Assert.Single(store.Items.Values);
        Assert.Equal(NewsletterSignupStatus.Delivered, saved.Status);
        Assert.Equal(1, saved.Attempts);
        Assert.Equal("I want news", saved.ConsentText);
        Assert.Equal("203.0.113.7", provider.Calls.Single().IpAddress);
    }

    [Fact]
    public async Task Rejected_TellsTheVisitor_AndIsNotRetried()
    {
        (NewsletterService service, MemoryStore store, ScriptedProvider provider) = Create(NewsletterResult.Rejected("compliance"));

        Assert.Equal(NewsletterSubmitOutcome.Rejected, await service.SubscribeAsync(Request()));
        Assert.Equal(NewsletterSignupStatus.Rejected, store.Items.Values.Single().Status);
        Assert.Equal(0, await service.RetryFailedAsync());
        Assert.Single(provider.Calls);
    }

    [Fact]
    public async Task Failed_IsAcceptedAndRetriedLater_WithoutTheIpAddress()
    {
        (NewsletterService service, MemoryStore store, ScriptedProvider provider) = Create(NewsletterResult.Failed("HTTP 503"));

        Assert.Equal(NewsletterSubmitOutcome.Accepted, await service.SubscribeAsync(Request()));
        Assert.Equal(NewsletterSignupStatus.Failed, store.Items.Values.Single().Status);

        provider.Next = NewsletterResult.Delivered("subscribed");
        Assert.Equal(1, await service.RetryFailedAsync());
        NewsletterSignup saved = store.Items.Values.Single();
        Assert.Equal(NewsletterSignupStatus.Delivered, saved.Status);
        Assert.Equal(2, saved.Attempts);
        Assert.Null(provider.Calls[^1].IpAddress);
    }

    [Fact]
    public async Task WithoutStorage_AFailureIsReportedToTheVisitor()
    {
        (NewsletterService service, MemoryStore store, _) = Create(NewsletterResult.Failed("down"), storeSignups: false);

        Assert.Equal(NewsletterSubmitOutcome.Unavailable, await service.SubscribeAsync(Request()));
        Assert.Empty(store.Items);
    }

    [Fact]
    public async Task UnknownConnection_IsKeptForRetryOnceConfigured()
    {
        (NewsletterService service, MemoryStore store, _) = Create(NewsletterResult.Delivered("x"));

        Assert.Equal(NewsletterSubmitOutcome.Accepted, await service.SubscribeAsync(Request(connection: "not-configured")));
        NewsletterSignup saved = store.Items.Values.Single();
        Assert.Equal(NewsletterSignupStatus.Failed, saved.Status);
        Assert.Contains("not-configured", saved.Detail, StringComparison.Ordinal);
    }

    private static NewsletterRequest Request(string connection = "news") => new(
        new NewsletterTarget(connection, "list-1", DoubleOptIn: true, ["website"]),
        "jane@example.com",
        "Jane",
        null,
        "I want news",
        "https://site.test/",
        "Home",
        new Dictionary<string, string> { ["utm_source"] = "google" },
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        NewsletterSignupSource.Newsletter,
        "203.0.113.7");

    private static (NewsletterService, MemoryStore, ScriptedProvider) Create(NewsletterResult result, bool storeSignups = true)
    {
        StarterKitOptions options = new();
        options.Marketing.StoreSignups = storeSignups;
        options.Marketing.Connections["news"] = new MarketingConnectionOptions { Provider = "scripted" };
        ScriptedProvider provider = new() { Next = result };
        MonitorOf monitor = new(options);
        MemoryStore store = new();
        NewsletterService service = new(new MarketingConnections(monitor, [provider]), store, monitor, NullLogger<NewsletterService>.Instance);
        return (service, store, provider);
    }

    private sealed class ScriptedProvider : INewsletterProvider
    {
        public NewsletterResult Next { get; set; } = NewsletterResult.Delivered("ok");

        public List<NewsletterSubscription> Calls { get; } = [];

        public string Id => "scripted";

        public string Name => "Scripted";

        public string ListLabel => "List";

        public string? Validate(MarketingConnectionOptions connection) => null;

        public DoubleOptInSupport DoubleOptIn(MarketingConnectionOptions connection) => DoubleOptInSupport.OnRequest;

        public Task<IReadOnlyList<NewsletterList>> GetListsAsync(MarketingConnectionOptions connection, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<NewsletterList>>([]);

        public Task<NewsletterResult> SubscribeAsync(MarketingConnectionOptions connection, NewsletterSubscription subscription, CancellationToken cancellationToken)
        {
            Calls.Add(subscription);
            return Task.FromResult(Next);
        }
    }

    private sealed class MemoryStore : INewsletterSignupStore
    {
        public Dictionary<Guid, NewsletterSignup> Items { get; } = [];

        public Task SaveAsync(NewsletterSignup signup, CancellationToken cancellationToken = default)
        {
            Items[signup.Key] = signup;
            return Task.CompletedTask;
        }

        public Task UpdateStatusAsync(Guid key, string status, int attempts, string? detail, CancellationToken cancellationToken = default)
        {
            Items[key] = Items[key] with { Status = status, Attempts = attempts, Detail = detail };
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<NewsletterSignup>> ListRetryableAsync(int maxAttempts, DateTime since, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NewsletterSignup>>(Items.Values
                .Where(s => s.Status == NewsletterSignupStatus.Failed && s.Attempts < maxAttempts && s.CreatedUtc >= since)
                .Take(take)
                .ToArray());

        public Task<IReadOnlyList<NewsletterSignup>> ListAsync(int skip, int take, IReadOnlyCollection<Guid>? pages = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<NewsletterSignup>>(Items.Values.Skip(skip).Take(take).ToArray());

        public Task<int> CountAsync(IReadOnlyCollection<Guid>? pages = null, CancellationToken cancellationToken = default) => Task.FromResult(Items.Count);

        public Task<IReadOnlyCollection<Guid>> PagesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyCollection<Guid>>(Items.Values.Select(s => s.PageKey).Distinct().ToArray());
    }

    private sealed class MonitorOf(StarterKitOptions value) : IOptionsMonitor<StarterKitOptions>
    {
        public StarterKitOptions CurrentValue => value;

        public StarterKitOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<StarterKitOptions, string?> listener) => null;
    }
}
