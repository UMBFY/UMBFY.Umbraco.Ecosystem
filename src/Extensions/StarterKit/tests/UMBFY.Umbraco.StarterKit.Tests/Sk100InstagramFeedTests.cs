using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.Instagram;
using UMBFY.Umbraco.StarterKit.Licensing;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.100 Instagram Feed: URL guards, media mapping, OAuth state, token store, feed cache, markup.</summary>
public sealed class Sk100InstagramFeedTests : IDisposable
{
    private readonly string _root;
    private readonly HostEnvironmentStub _env;

    public Sk100InstagramFeedTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "umbfy-ig-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _env = new HostEnvironmentStub(_root);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch
        {
            // best-effort cleanup
        }
    }

    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());

    [Theory]
    [InlineData("https://www.instagram.com/p/AbCdEf/", true)]
    [InlineData("https://instagram.com/reel/AbCdEf/", true)]
    [InlineData("https://www.instagram.com/tv/AbCdEf/", true)]
    [InlineData("http://www.instagram.com/p/AbCdEf/", false)]
    [InlineData("https://evil.example/p/AbCdEf/", false)]
    [InlineData("https://www.instagram.com.evil.example/p/x/", false)]
    [InlineData("https://user:pass@www.instagram.com/p/x/", false)]
    public void PermalinkGuard_AcceptsOnlyHttpsInstagramHosts(string url, bool allowed) =>
        Assert.Equal(allowed, InstagramUrlGuard.IsCuratedPostUrl(url));

    [Theory]
    [InlineData("https://scontent.cdninstagram.com/v/t51.jpg", true)]
    [InlineData("https://instagram.fbcdn.net/v/t51.jpg", true)]
    [InlineData("https://scontent-lhr8-1.cdninstagram.com/v/t51.jpg", true)]
    [InlineData("https://evil.example/t.jpg", false)]
    [InlineData("https://instagram.evil.example/t.jpg", false)]
    [InlineData("https://notcdninstagram.com/t.jpg", false)]
    [InlineData("javascript:alert(1)", false)]
    public void MediaUrlGuard_RequiresHttpsCdnHosts(string url, bool allowed) =>
        Assert.Equal(allowed, InstagramUrlGuard.IsAllowedMediaUrl(url));

    [Fact]
    public void MediaMapper_MapsImageReelAndChildren_AndDropsBadUrls()
    {
        InstagramMediaMapper mapper = new();
        using JsonDocument doc = JsonDocument.Parse(
            """
            {
              "id": "1",
              "media_type": "CAROUSEL_ALBUM",
              "media_url": "https://scontent.cdninstagram.com/a.jpg",
              "permalink": "https://www.instagram.com/p/abc/",
              "caption": "Hello <script>x</script>",
              "timestamp": "2026-01-02T03:04:05+00:00",
              "children": {
                "data": [
                  { "id": "2", "media_type": "IMAGE", "media_url": "https://scontent.cdninstagram.com/b.jpg", "permalink": "https://www.instagram.com/p/abc/" },
                  { "id": "3", "media_type": "REELS", "thumbnail_url": "https://evil.example/bad.jpg", "permalink": "https://www.instagram.com/reel/xyz/" }
                ]
              }
            }
            """);
        InstagramMediaItem? item = mapper.Map(doc.RootElement);
        Assert.NotNull(item);
        Assert.Equal(InstagramMediaType.CarouselAlbum, item!.MediaType);
        Assert.Equal("Hello <script>x</script>", item.Caption);
        Assert.NotNull(item.Children);
        Assert.Equal(2, item.Children!.Count);
        Assert.Null(item.Children[1].ThumbnailUrl);
        Assert.Equal(InstagramMediaType.Reel, item.Children[1].MediaType);
    }

    [Fact]
    public void OAuthState_RejectsInvalidTamperedAndDoubleConsume()
    {
        InstagramOAuthStateStore store = new(Protection());
        Guid website = Guid.NewGuid();
        Guid settings = Guid.NewGuid();
        string state = store.Create(new InstagramOAuthState(website, settings));
        Assert.Equal(new InstagramOAuthState(website, settings), store.TryRead(state));
        Assert.Equal(new InstagramOAuthState(website, settings), store.TryConsume(state));
        Assert.Null(store.TryConsume(state));
        Assert.Null(store.TryConsume("not-a-state"));
        Assert.Null(store.TryConsume(state[..^2] + "AA"));
        Assert.Null(store.TryConsume(""));
        Assert.Null(store.TryConsume(null));
    }

    [Fact]
    public void OAuthState_WorksOnAnotherServerSharingTheKeyRing_AndNotWithAnotherKeyRing()
    {
        IDataProtectionProvider shared = Protection();
        string state = new InstagramOAuthStateStore(shared).Create(new InstagramOAuthState(Guid.NewGuid(), null));

        // A second node (or the same one after a restart) with the same Data Protection keys accepts it.
        Assert.NotNull(new InstagramOAuthStateStore(shared).TryConsume(state));

        // A different key ring cannot read or forge it.
        Assert.Null(new InstagramOAuthStateStore(DataProtectionProvider.Create("UMBFY.Tests.Other")).TryConsume(state));
    }

    [Fact]
    public async Task TokenStore_EncryptsAtRest_AndNeverWritesPlaintext()
    {
        IDataProtectionProvider protection = DataProtectionProvider.Create("UMBFY.Tests.Instagram");
        InstagramTokenService tokens = new(protection, _env, NullLogger<InstagramTokenService>.Instance);
        Guid id = Guid.NewGuid();
        const string secret = "IGQVJ.test-token-value-never-log";
        await tokens.SaveAsync(id, secret);
        string path = Path.Combine(_root, "umbraco", "Data", "UMBFY.StarterKit", "instagram", "tokens", id.ToString("N") + ".token");
        Assert.True(File.Exists(path));
        string onDisk = await File.ReadAllTextAsync(path);
        Assert.DoesNotContain(secret, onDisk, StringComparison.Ordinal);
        Assert.Equal(secret, await tokens.GetAsync(id));
        await tokens.DeleteAsync(id);
        Assert.Null(await tokens.GetAsync(id));
    }

    [Fact]
    public async Task FeedService_ServesCache_AndFallsBackOnApiFailure()
    {
        Guid website = Guid.NewGuid();
        Guid connectionId = Guid.NewGuid();
        InstagramConnectionStore store = new(_env);
        IDataProtectionProvider protection = DataProtectionProvider.Create("UMBFY.Tests.Instagram");
        InstagramTokenService tokens = new(protection, _env, NullLogger<InstagramTokenService>.Instance);
        await tokens.SaveAsync(connectionId, "token");
        await store.SaveAsync(new InstagramConnection
        {
            ConnectionId = connectionId,
            WebsiteId = website,
            InstagramAccountId = "ig",
            Username = "demo",
            Status = InstagramConnectionStatus.Connected,
            Mode = "manual",
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-2),
            UpdatedAt = DateTimeOffset.UtcNow.AddDays(-2),
        });

        MockApi api = new();
        api.Media = [new InstagramMediaItem { Id = "1", Permalink = "https://www.instagram.com/p/a/", MediaUrl = "https://scontent.cdninstagram.com/a.jpg" }];
        InstagramCacheService cache = new(new MemoryCache(new MemoryCacheOptions()), Monitor(new StarterKitOptions()));
        InstagramTokenRefresh refresh = new(api, tokens, store, NullLogger<InstagramTokenRefresh>.Instance);
        InstagramFeedService feed = new(store, tokens, api, cache, refresh, Monitor(new StarterKitOptions()), NullLogger<InstagramFeedService>.Instance);

        InstagramFeedSnapshot? first = await feed.RefreshAsync(connectionId);
        Assert.NotNull(first);
        Assert.Single(first!.Items);

        api.ThrowStatus = 500;
        InstagramFeedSnapshot? second = await feed.GetFeedAsync(connectionId, website, 9);
        Assert.NotNull(second);
        Assert.Single(second!.Items);

        Assert.Null(await feed.GetFeedAsync(connectionId, Guid.NewGuid(), 9));
    }

    [Fact]
    public async Task ConnectionService_RejectsCrossSiteDisconnect()
    {
        Guid website = Guid.NewGuid();
        InstagramConnectionStore store = new(_env);
        IDataProtectionProvider protection = DataProtectionProvider.Create("UMBFY.Tests.Instagram");
        InstagramTokenService tokens = new(protection, _env, NullLogger<InstagramTokenService>.Instance);
        MockApi api = new();
        InstagramCacheService cache = new(new MemoryCache(new MemoryCacheOptions()), Monitor(new StarterKitOptions()));
        InstagramTokenRefresh refresh = new(api, tokens, store, NullLogger<InstagramTokenRefresh>.Instance);
        InstagramFeedService feed = new(store, tokens, api, cache, refresh, Monitor(new StarterKitOptions()), NullLogger<InstagramFeedService>.Instance);
        InstagramOAuthStateStore oauth = new(Protection());
        InstagramConnectionService connections = new(store, tokens, api, feed, cache, oauth, Monitor(new StarterKitOptions()));

        api.Account = new InstagramAccountInfo("99", "harbor", "Harbor", null);
        api.Media = [new InstagramMediaItem { Id = "1", Permalink = "https://www.instagram.com/p/a/", MediaUrl = "https://scontent.cdninstagram.com/a.jpg" }];
        InstagramConnectionSummary summary = await connections.ConnectWithManualTokenAsync(website, "manual-token");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            connections.DisconnectAsync(summary.ConnectionId, Guid.NewGuid()));
        await connections.DisconnectAsync(summary.ConnectionId, website);
        Assert.Empty(await connections.ListAsync(website));
    }

    [Fact]
    public async Task ConnectionService_OAuthComplete_RequiresValidState()
    {
        InstagramConnectionStore store = new(_env);
        IDataProtectionProvider protection = DataProtectionProvider.Create("UMBFY.Tests.Instagram");
        InstagramTokenService tokens = new(protection, _env, NullLogger<InstagramTokenService>.Instance);
        MockApi api = new();
        InstagramCacheService cache = new(new MemoryCache(new MemoryCacheOptions()), Monitor(new StarterKitOptions()));
        InstagramTokenRefresh refresh = new(api, tokens, store, NullLogger<InstagramTokenRefresh>.Instance);
        InstagramFeedService feed = new(store, tokens, api, cache, refresh, Monitor(new StarterKitOptions()), NullLogger<InstagramFeedService>.Instance);
        InstagramOAuthStateStore oauth = new(Protection());
        StarterKitOptions options = new()
        {
            Instagram = { AppId = "app", AppSecret = "secret", RedirectUri = "https://example.com/umbraco/umbfy/instagram/callback" },
        };
        InstagramConnectionService connections = new(store, tokens, api, feed, cache, oauth, Monitor(options));

        await Assert.ThrowsAsync<InstagramApiException>(() => connections.CompleteOAuthAsync("bad", "code"));

        Guid settingsId = Guid.NewGuid();
        string url = connections.CreateOAuthAuthorizeUrl(Guid.NewGuid(), settingsId, out string state);
        Assert.Contains("instagram_business_basic", url, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", url, StringComparison.Ordinal);
        Assert.DoesNotContain(options.Instagram.AppSecret, url, StringComparison.Ordinal);

        api.Account = new InstagramAccountInfo("1", "oauth_user", null, null);
        api.ExchangeCodeToken = "short";
        api.LongLivedToken = "long";
        api.Media = [];
        InstagramOAuthCompletion completion = await connections.CompleteOAuthAsync(state, "auth-code");
        Assert.Equal("oauth_user", completion.Connection.Username);
        Assert.Equal("oauth", completion.Connection.Mode);
        Assert.Equal(settingsId, completion.SiteSettingsId);
        Assert.DoesNotContain("long", JsonSerializer.Serialize(completion), StringComparison.Ordinal);
        await Assert.ThrowsAsync<InstagramApiException>(() => connections.CompleteOAuthAsync(state, "auth-code"));
    }

    [Fact]
    public async Task ExpiredToken_GraphCode190_MarksTheConnectionExpired()
    {
        (InstagramConnectionStore store, InstagramFeedService feed, MockApi api, Guid connectionId, _) = await FeedWithConnectionAsync(expiresAt: null);

        // Graph reports an expired or revoked token as HTTP 400 with error code 190.
        api.ThrowException = new InstagramApiException(400, "OAuthException: Error validating access token", InstagramApiException.InvalidTokenCode);
        await feed.RefreshAsync(connectionId);

        InstagramConnection? connection = await store.GetAsync(connectionId);
        Assert.Equal(InstagramConnectionStatus.Expired, connection!.Status);
    }

    [Fact]
    public async Task OtherApiFailures_KeepTheConnection_AndServeTheLastFeed()
    {
        (InstagramConnectionStore store, InstagramFeedService feed, MockApi api, Guid connectionId, Guid website) = await FeedWithConnectionAsync(expiresAt: null);
        Assert.NotNull(await feed.RefreshAsync(connectionId));

        api.ThrowException = new InstagramApiException(400, "Application request limit reached", 4);
        Assert.NotNull(await feed.RefreshAsync(connectionId));
        Assert.Equal(InstagramConnectionStatus.Connected, (await store.GetAsync(connectionId))!.Status);
        Assert.NotNull(feed.GetCachedFeed(connectionId, website, 9));
    }

    [Fact]
    public async Task ManualToken_WithUnknownExpiry_IsRefreshed_AtMostOnceADay()
    {
        (InstagramConnectionStore store, InstagramFeedService feed, MockApi api, Guid connectionId, _) = await FeedWithConnectionAsync(expiresAt: null);

        await feed.RefreshAsync(connectionId);
        await feed.RefreshAsync(connectionId);

        Assert.Equal(1, api.RefreshCalls);
        InstagramConnection? connection = await store.GetAsync(connectionId);
        Assert.NotNull(connection!.TokenExpiresAt);
        Assert.NotNull(connection.LastTokenRefreshAttemptAt);
    }

    [Fact]
    public async Task RenderPath_ReadsTheSavedSnapshotOnly_AndNeverCallsInstagram()
    {
        (_, InstagramFeedService feed, MockApi api, Guid connectionId, Guid website) = await FeedWithConnectionAsync(expiresAt: DateTimeOffset.UtcNow.AddDays(50));
        Assert.NotNull(await feed.RefreshAsync(connectionId));
        int callsBefore = api.MediaCalls;

        InstagramFeedSnapshot? rendered = feed.GetCachedFeed(connectionId, website, 9);
        Assert.NotNull(rendered);
        Assert.Single(rendered!.Items);
        Assert.Equal(callsBefore, api.MediaCalls);

        // Another website's page never gets this connection's posts.
        Assert.Null(feed.GetCachedFeed(connectionId, Guid.NewGuid(), 9));
    }

    [Fact]
    public async Task RenderPath_WithNoSnapshotYet_ReturnsAtOnce()
    {
        (_, InstagramFeedService feed, MockApi api, Guid connectionId, Guid website) = await FeedWithConnectionAsync(expiresAt: DateTimeOffset.UtcNow.AddDays(50));
        api.Delay = TimeSpan.FromSeconds(5);

        System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.Null(feed.GetCachedFeed(connectionId, website, 9));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), "Rendering waited on Instagram.");
    }

    [Fact]
    public void ApiClient_ReadsTheGraphErrorCode()
    {
        (string message, int? code) = InstagramApiClient.SummarizeError(
            """{"error":{"message":"Error validating access token","type":"OAuthException","code":190}}""");
        Assert.Equal(InstagramApiException.InvalidTokenCode, code);
        Assert.Contains("OAuthException", message, StringComparison.Ordinal);
        Assert.True(new InstagramApiException(400, message, code).IsTokenInvalid);
        Assert.False(new InstagramApiException(400, "rate limited", 4).IsTokenInvalid);
    }

    [Fact]
    public void OAuthCallback_ReturnsToTheInstagramTab_OnTheBackofficeOnly()
    {
        Guid settings = Guid.NewGuid();
        string ok = InstagramOAuthEndpointExtensions.BackofficeResultUrl(settings, success: true, "Connected @harbor");
        Assert.StartsWith("/umbraco/section/content/workspace/document/edit/" + settings.ToString("D") + "/invariant/view/instagram?", ok, StringComparison.Ordinal);
        Assert.Contains("umbfyIg=ok", ok, StringComparison.Ordinal);

        string err = InstagramOAuthEndpointExtensions.BackofficeResultUrl(null, success: false, "https://evil.example/&x=<script>");
        Assert.StartsWith("/umbraco/section/content?umbfyIg=err&umbfyIgMsg=", err, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", err, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConnectionStore_CachedReads_SeeEveryWrite()
    {
        InstagramConnectionStore store = new(_env);
        Guid website = Guid.NewGuid();
        Assert.Empty(store.ListCached(website));
        InstagramConnection connection = new() { ConnectionId = Guid.NewGuid(), WebsiteId = website, Username = "a" };
        await store.SaveAsync(connection);
        Assert.Single(store.ListCached(website));
        Assert.NotNull(store.FindCached(connection.ConnectionId));
        await store.DeleteAsync(connection.ConnectionId);
        Assert.Empty(store.ListCached(website));

        // A fresh instance (another request scope, or after a restart) loads what was saved.
        await store.SaveAsync(connection);
        Assert.Single(new InstagramConnectionStore(_env).ListCached(website));
    }

    private async Task<(InstagramConnectionStore Store, InstagramFeedService Feed, MockApi Api, Guid ConnectionId, Guid WebsiteId)> FeedWithConnectionAsync(
        DateTimeOffset? expiresAt)
    {
        Guid website = Guid.NewGuid();
        Guid connectionId = Guid.NewGuid();
        InstagramConnectionStore store = new(_env);
        InstagramTokenService tokens = new(Protection(), _env, NullLogger<InstagramTokenService>.Instance);
        await tokens.SaveAsync(connectionId, "token");
        await store.SaveAsync(new InstagramConnection
        {
            ConnectionId = connectionId,
            WebsiteId = website,
            InstagramAccountId = "ig",
            Username = "demo",
            Status = InstagramConnectionStatus.Connected,
            Mode = "manual",
            TokenExpiresAt = expiresAt,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-2),
            UpdatedAt = DateTimeOffset.UtcNow.AddDays(-2),
        });

        MockApi api = new()
        {
            Media = [new InstagramMediaItem { Id = "1", Permalink = "https://www.instagram.com/p/a/", MediaUrl = "https://scontent.cdninstagram.com/a.jpg" }],
        };
        InstagramCacheService cache = new(new MemoryCache(new MemoryCacheOptions()), Monitor(new StarterKitOptions()));
        InstagramTokenRefresh refresh = new(api, tokens, store, NullLogger<InstagramTokenRefresh>.Instance);
        InstagramFeedService feed = new(store, tokens, api, cache, refresh, Monitor(new StarterKitOptions()), NullLogger<InstagramFeedService>.Instance);
        return (store, feed, api, connectionId, website);
    }

    private static readonly IDataProtectionProvider SharedProtection = DataProtectionProvider.Create("UMBFY.Tests.Instagram");

    private static IDataProtectionProvider Protection() => SharedProtection;

    [Fact]
    public void Markup_RendersGridCarouselMasonry_AndEscapesCaptions()
    {
        InstagramFeedContent content = new(
            "Follow us",
            InstagramUsername: "harbor",
            Items:
            [
                new("1", "https://www.instagram.com/p/a/", "https://scontent.cdninstagram.com/a.jpg", "<b>Hi</b>", false),
                new("2", "https://www.instagram.com/reel/b/", "https://scontent.cdninstagram.com/b.jpg", "Reel clip", true),
            ],
            MaxPosts: 9,
            ShowCaptions: true,
            ShowInstagramIcon: true,
            ShowReels: true,
            ShowFollowButton: true);

        string grid = Renderer.RenderInstagramFeed(new(content, "grid", StarterKitConstants.DefaultThemeId, "umbfy-block"));
        Assert.Contains("umbfy-instagram__list--grid", grid, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;Hi&lt;/b&gt;", grid, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>Hi</b>", grid, StringComparison.Ordinal);
        Assert.Contains("umbfy-instagram__item--reel", grid, StringComparison.Ordinal);
        Assert.Contains("Follow @harbor on Instagram", grid, StringComparison.Ordinal);

        string carousel = Renderer.RenderInstagramFeed(new(content, "carousel", StarterKitConstants.DefaultThemeId, "umbfy-block"));
        Assert.Contains("data-umbfy-carousel", carousel, StringComparison.Ordinal);
        Assert.Contains("umbfy-carousel__button", carousel, StringComparison.Ordinal);

        string masonry = Renderer.RenderInstagramFeed(new(content, "masonry", StarterKitConstants.DefaultThemeId, "umbfy-block"));
        Assert.Contains("umbfy-instagram__list--masonry", masonry, StringComparison.Ordinal);

        string empty = Renderer.RenderInstagramFeed(new(
            new InstagramFeedContent("Empty", ManualPostUrls: ["https://evil.example/p/x/"]),
            "grid",
            StarterKitConstants.DefaultThemeId,
            "umbfy-block"));
        Assert.Contains("No Instagram posts to show yet", empty, StringComparison.Ordinal);

        // No posts yet but a Follow link: a call to action, not a "no posts" notice on the live site.
        string followOnly = Renderer.RenderInstagramFeed(new(
            new InstagramFeedContent("Follow us", InstagramUsername: "@harbor"),
            "grid",
            StarterKitConstants.DefaultThemeId,
            "umbfy-block"));
        Assert.Contains("Follow @harbor on Instagram", followOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("No Instagram posts to show yet", followOnly, StringComparison.Ordinal);
    }

    [Fact]
    public void Schema_SetsUpInstagramFeed_LikeTheOtherBlocks()
    {
        Type installer = typeof(StarterKitComponentSchemaInstaller);
        T Field<T>(string name) => (T)installer.GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

        // Shared heading (title, tag, eyebrow) and chrome (background, spacing, visibility), like Gallery and Map.
        Assert.Contains(ComponentSchemaAliases.InstagramFeedContentKey, Field<Guid[]>("HeadingCompositionTargets"));
        Assert.Contains(ComponentSchemaAliases.InstagramFeedContentKey, Field<Guid[]>("HeadingEditorElements"));
        Assert.Contains(ComponentSchemaAliases.InstagramFeedSettingsKey, Field<Guid[]>("ChromeCompositionTargets"));
        Assert.Contains(ComponentSchemaAliases.InstagramFeedSettingsKey, Field<Guid[]>("GridSettingsKeys"));

        (Guid Element, string[] ContentOrder) tab = Assert.Single(
            Field<(Guid Element, string[] ContentOrder)[]>("ContentTabLayouts"),
            t => t.Element == ComponentSchemaAliases.InstagramFeedContentKey);
        Assert.Equal("heading", tab.ContentOrder[0]);
        Assert.Equal("buttons", tab.ContentOrder[^1]);

        Assert.Equal(["showCaptions", "showInstagramIcon", "showReels", "showFollowButton"], StarterKitComponentSchemaInstaller.InstagramToggleAliases);
        Assert.Equal(ComponentSchemaAliases.InstagramFeedContent, UMBFY.Umbraco.StarterKit.StarterSites.BlueprintValueConverter.BlockTypes["instagram"]);
    }

    [Fact]
    public void FeatureCatalog_IncludesInstagramFeed()
    {
        Assert.Contains(UmbfyFeatureCatalog.All, f => f.Key == StarterKitConstants.InstagramFeedComponentId);
        Assert.Equal(ComponentSchemaAliases.InstagramFeedContent, "umbfyInstagramFeed");
        Assert.Equal("starter-kit-component-schema-v29", ComponentSchemaAliases.SchemaInstallerVersion);
    }

    [Fact]
    public void ApiClient_RedactsSecretsInLoggedBodies()
    {
        MethodInfo? redact = typeof(InstagramApiClient).GetMethod("Redact", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(redact);
        string result = (string)redact!.Invoke(null, ["access_token=IGQVJ.secret&client_secret=abc&code=xyz"])!;
        Assert.DoesNotContain("IGQVJ.secret", result, StringComparison.Ordinal);
        Assert.Contains("access_token=[redacted]", result, StringComparison.Ordinal);
        Assert.Contains("client_secret=[redacted]", result, StringComparison.Ordinal);
    }

    private static IOptionsMonitor<StarterKitOptions> Monitor(StarterKitOptions value) => new OptionsMonitorStub(value);

    private sealed class OptionsMonitorStub(StarterKitOptions value) : IOptionsMonitor<StarterKitOptions>
    {
        public StarterKitOptions CurrentValue => value;
        public StarterKitOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<StarterKitOptions, string?> listener) => null;
    }

    private sealed class MockApi : IInstagramApiClient
    {
        public InstagramAccountInfo Account { get; set; } = new("0", "x", null, null);
        public IReadOnlyList<InstagramMediaItem> Media { get; set; } = [];
        public int? ThrowStatus { get; set; }
        public string ExchangeCodeToken { get; set; } = "short";
        public string LongLivedToken { get; set; } = "long";

        public Task<InstagramTokenExchangeResult> ExchangeAuthorizationCodeAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult(new InstagramTokenExchangeResult(ExchangeCodeToken, null, "1", null));

        public Task<InstagramTokenExchangeResult> ExchangeForLongLivedAsync(string shortLivedToken, CancellationToken cancellationToken = default) =>
            Task.FromResult(new InstagramTokenExchangeResult(LongLivedToken, DateTimeOffset.UtcNow.AddDays(60), null, null));

        public int RefreshCalls { get; private set; }
        public int MediaCalls { get; private set; }
        public Exception? ThrowException { get; set; }
        public TimeSpan Delay { get; set; }

        public Task<InstagramTokenExchangeResult> RefreshLongLivedAsync(string longLivedToken, CancellationToken cancellationToken = default)
        {
            RefreshCalls++;
            return Task.FromResult(new InstagramTokenExchangeResult(longLivedToken + "-r", DateTimeOffset.UtcNow.AddDays(60), null, null));
        }

        public Task<InstagramAccountInfo> GetAccountAsync(string accessToken, CancellationToken cancellationToken = default) =>
            Task.FromResult(Account);

        public async Task<IReadOnlyList<InstagramMediaItem>> GetRecentMediaAsync(string accessToken, int limit, CancellationToken cancellationToken = default)
        {
            MediaCalls++;
            if (Delay > TimeSpan.Zero)
            {
                await Task.Delay(Delay, cancellationToken).ConfigureAwait(false);
            }

            if (ThrowException is not null)
            {
                throw ThrowException;
            }

            if (ThrowStatus is int status)
            {
                throw new InstagramApiException(status, "rate limited");
            }

            return Media;
        }
    }

    private sealed class HostEnvironmentStub : IHostEnvironment
    {
        public HostEnvironmentStub(string root) => ContentRootPath = root;
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; }
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
