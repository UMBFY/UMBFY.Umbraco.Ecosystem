using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Conflicts;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Infrastructure;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Realtime;
using UMBFY.Umbraco.Collaboration.Resources;
using UMBFY.Umbraco.Collaboration.Services;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.IntegrationTests;

/// <summary>
/// Two-node SignalR + Redis presence proof for COL-08.
/// Requires Redis at 127.0.0.1:6379.
/// </summary>
public sealed class DistributedPresenceIntegrationTests
{
    private static readonly Guid SarahKey = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid JohnKey = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Cross_Node_Presence_And_Editing_Events_Propagate()
    {
        string prefix = $"umbfy:collaboration:it:{Guid.NewGuid():N}:";
        await using ConnectionMultiplexer multiplexer = await ConnectRedisAsync();
        SharedRedisConnection redis = new(multiplexer, prefix);

        await using DistributedNode nodeA = await DistributedNode.StartAsync(redis, SarahKey, "Sarah");
        await using DistributedNode nodeB = await DistributedNode.StartAsync(redis, JohnKey, "John");

        await using HubConnection sarah = nodeA.CreateClient();
        await using HubConnection john = nodeB.CreateClient();

        ConcurrentQueue<ResourceActivityChangeDto> johnActivity = new();
        john.On<ResourceActivityChangeDto>(
            SignalREditingAwarenessChangePublisher.ResourceActivityChangedMethod,
            johnActivity.Enqueue);

        await sarah.StartAsync();
        await john.StartAsync();

        PresenceSnapshotDto snapshot = await john.InvokeAsync<PresenceSnapshotDto>("GetPresenceSnapshot");
        Assert.Contains(snapshot.Users, u => u.UserKey == SarahKey.ToString("D"));
        Assert.Contains(snapshot.Users, u => u.UserKey == JohnKey.ToString("D"));

        Guid contentId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        SetResourceAck johnEnter = await john.InvokeAsync<SetResourceAck>(
            "SetCurrentResource",
            new SetResourceRequest
            {
                ResourceType = "content",
                ResourceId = contentId.ToString("D"),
            });
        Assert.True(johnEnter.Accepted);

        SetResourceAck enter = await sarah.InvokeAsync<SetResourceAck>(
            "SetCurrentResource",
            new SetResourceRequest
            {
                ResourceType = "content",
                ResourceId = contentId.ToString("D"),
            });
        Assert.True(enter.Accepted);

        SetActivityAck editing = await sarah.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest { Activity = "Editing" });
        Assert.True(editing.Accepted);
        Assert.True(editing.Changed);

        await WaitUntilAsync(() => johnActivity.Any(c =>
            c.Resource.ResourceKey == $"content:{contentId:D}"
            && c.User.UserKey == SarahKey.ToString("D")
            && c.User.Activity == "Editing"));

        IPresenceStore storeB = nodeB.Services.GetRequiredService<IPresenceStore>();
        IReadOnlyList<PresenceSession> onResource =
            await storeB.GetSessionsForResourceAsync($"content:{contentId:D}");
        Assert.Contains(onResource, s => s.UserKey == SarahKey.ToString("D"));
        Assert.Contains(onResource, s => s.ResourceActivity == ResourceActivity.Editing);

        await CleanupPrefixAsync(multiplexer, prefix);
    }

    [Fact]
    public async Task Cross_Node_Conflict_State_Is_Visible_Via_Shared_Store()
    {
        string prefix = $"umbfy:collaboration:it:{Guid.NewGuid():N}:";
        await using ConnectionMultiplexer multiplexer = await ConnectRedisAsync();
        SharedRedisConnection redis = new(multiplexer, prefix);

        await using DistributedNode nodeA = await DistributedNode.StartAsync(redis, SarahKey, "Sarah");
        await using DistributedNode nodeB = await DistributedNode.StartAsync(redis, JohnKey, "John");

        await using HubConnection sarah = nodeA.CreateClient();
        await sarah.StartAsync();

        Guid contentId = Guid.Parse("bbbbbbbb-bbbb-cccc-dddd-eeeeeeeeeeee");
        await sarah.InvokeAsync<SetResourceAck>(
            "SetCurrentResource",
            new SetResourceRequest
            {
                ResourceType = "content",
                ResourceId = contentId.ToString("D"),
            });
        await sarah.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest { Activity = "UnsavedChanges" });

        IPresenceStore storeA = nodeA.Services.GetRequiredService<IPresenceStore>();
        IPresenceStore storeB = nodeB.Services.GetRequiredService<IPresenceStore>();
        PresenceSession? sarahSession = (await storeA.GetSessionsForUserAsync(SarahKey.ToString("D"))).Single();
        sarahSession.ApplyConflictEvaluation(ResourceRevision.Create("99"));
        await storeA.UpsertSessionAsync(sarahSession);

        PresenceSession? observed = await storeB.FindByConnectionIdAsync(sarahSession.ConnectionId);
        Assert.NotNull(observed);
        Assert.Equal(ConflictState.ConflictRisk, observed.ConflictState);
        Assert.Equal("1", observed.BaselineRevision?.Value);
        Assert.Equal("99", observed.LastKnownLatestRevision?.Value);

        await CleanupPrefixAsync(multiplexer, prefix);
    }

    [Fact]
    public async Task Cross_Node_Expiry_Removes_Crashed_Node_Session()
    {
        string prefix = $"umbfy:collaboration:it:{Guid.NewGuid():N}:";
        await using ConnectionMultiplexer multiplexer = await ConnectRedisAsync();
        SharedRedisConnection redis = new(multiplexer, prefix);

        PresenceOptions shortLived = new()
        {
            HeartbeatInterval = TimeSpan.FromSeconds(1),
            AwayAfter = TimeSpan.FromSeconds(2),
            SessionExpiresAfter = TimeSpan.FromSeconds(3),
            CleanupInterval = TimeSpan.FromSeconds(1),
        };

        RedisPresenceStore nodeA = new(redis, Options.Create(shortLived), NullLogger<RedisPresenceStore>.Instance);
        RedisPresenceStore nodeB = new(redis, Options.Create(shortLived), NullLogger<RedisPresenceStore>.Instance);

        DateTimeOffset now = DateTimeOffset.Parse("2026-08-26T12:00:00Z");
        PresenceSession sarah = new(
            Guid.NewGuid().ToString("N"),
            new CollaborationUser(SarahKey.ToString("D"), "Sarah"),
            "conn-sarah",
            now.AddSeconds(-30),
            now.AddSeconds(-30),
            now.AddSeconds(-30),
            isActive: true);
        PresenceSession john = new(
            Guid.NewGuid().ToString("N"),
            new CollaborationUser(JohnKey.ToString("D"), "John"),
            "conn-john",
            now,
            now,
            now,
            isActive: true);

        await nodeA.UpsertSessionAsync(sarah);
        await nodeB.UpsertSessionAsync(john);

        Assert.NotNull(await nodeB.FindByConnectionIdAsync("conn-sarah"));

        IReadOnlyList<PresenceSession> removed = await nodeB.RemoveExpiredAsync(now, shortLived.SessionExpiresAfter);
        Assert.Contains(removed, s => s.ConnectionId == "conn-sarah");
        Assert.Null(await nodeB.FindByConnectionIdAsync("conn-sarah"));
        Assert.NotNull(await nodeA.FindByConnectionIdAsync("conn-john"));

        await CleanupPrefixAsync(multiplexer, prefix);
    }

    [Fact]
    public async Task Independent_Nodes_Degrade_And_Recover_After_Redis_Network_Outage()
    {
        string prefix = $"umbfy:collaboration:it:{Guid.NewGuid():N}:";
        await using ConnectionMultiplexer observer = await ConnectRedisAsync();
        await using RedisNetworkFaultProxy proxy = new();
        string endpoint = $"127.0.0.1:{proxy.Port},abortConnect=false";
        using CollaborationRedisConnection redisA = CreateProductionConnection(endpoint, prefix);
        using CollaborationRedisConnection redisB = CreateProductionConnection(endpoint, prefix);
        Assert.NotEqual(redisA.NodeId, redisB.NodeId);

        try
        {
            await using DistributedNode nodeA = await DistributedNode.StartAsync(redisA, SarahKey, "Sarah", endpoint);
            await using DistributedNode nodeB = await DistributedNode.StartAsync(redisB, JohnKey, "John", endpoint);
            IPresenceStore storeA = nodeA.Services.GetRequiredService<IPresenceStore>();
            IPresenceStore storeB = nodeB.Services.GetRequiredService<IPresenceStore>();

            // Establish both production multiplexers before the SignalR OnConnected callbacks.
            await WaitUntilAsync(() => redisA.IsStoreReachable && redisB.IsStoreReachable, 30000);
            await using HubConnection sarah = nodeA.CreateClient();
            await using HubConnection john = nodeB.CreateClient();
            await sarah.StartAsync().WaitAsync(TimeSpan.FromSeconds(30));
            await john.StartAsync().WaitAsync(TimeSpan.FromSeconds(30));
            // A completed client handshake is not the server's OnConnectedAsync completion.
            // Invoke a hub method on each client before testing the shared store.
            await sarah.InvokeAsync<PresenceSnapshotDto>("GetPresenceSnapshot").WaitAsync(TimeSpan.FromSeconds(30));
            await john.InvokeAsync<PresenceSnapshotDto>("GetPresenceSnapshot").WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Contains(await storeB.GetAllSessionsAsync(), s => s.UserKey == SarahKey.ToString("D"));
            Assert.Contains(await storeA.GetAllSessionsAsync(), s => s.UserKey == JohnKey.ToString("D"));

            proxy.Disconnect();
            try
            {
                await WaitUntilAsync(() => !redisA.IsStoreReachable && !redisB.IsStoreReachable, 30000);
                // Production store degrades to empty results, not stale local presence or a thrown Redis exception.
                Assert.Empty(await storeA.GetAllSessionsAsync().WaitAsync(TimeSpan.FromSeconds(10)));
                Assert.Empty(await storeB.GetAllSessionsAsync().WaitAsync(TimeSpan.FromSeconds(10)));
            }
            finally
            {
                // Restore connectivity before disposing the SignalR clients/hosts, even on assertion failure.
                proxy.Reconnect();
            }
            await WaitUntilAsync(() => redisA.IsStoreReachable && redisB.IsStoreReachable, 60000);

            // Keep both server hosts and their original production Redis connections. Reconnect editors, as
            // the backoffice does, and verify that the live SignalR backplane recovered as well as the store.
            await sarah.StopAsync().WaitAsync(TimeSpan.FromSeconds(30));
            await john.StopAsync().WaitAsync(TimeSpan.FromSeconds(30));
            await using HubConnection recoveredSarah = nodeA.CreateClient();
            await using HubConnection recoveredJohn = nodeB.CreateClient();
            ConcurrentQueue<ResourceActivityChangeDto> received = new();
            recoveredJohn.On<ResourceActivityChangeDto>(
                SignalREditingAwarenessChangePublisher.ResourceActivityChangedMethod, received.Enqueue);
            await recoveredSarah.StartAsync().WaitAsync(TimeSpan.FromSeconds(30));
            await recoveredJohn.StartAsync().WaitAsync(TimeSpan.FromSeconds(30));

            Guid resource = Guid.NewGuid();
            SetResourceRequest claim = new() { ResourceType = "content", ResourceId = resource.ToString("D") };
            Assert.True((await recoveredJohn.InvokeAsync<SetResourceAck>("SetCurrentResource", claim)).Accepted);
            Assert.True((await recoveredSarah.InvokeAsync<SetResourceAck>("SetCurrentResource", claim)).Accepted);
            Assert.True((await recoveredSarah.InvokeAsync<SetActivityAck>("SetActivity",
                new SetActivityRequest { Activity = "Editing" })).Accepted);

            await WaitUntilAsync(() => received.Any(c => c.Resource.ResourceKey == $"content:{resource:D}"
                && c.User.UserKey == SarahKey.ToString("D") && c.User.Activity == "Editing"), 30000);
            Assert.Contains(await storeB.GetSessionsForResourceAsync($"content:{resource:D}"),
                s => s.UserKey == SarahKey.ToString("D") && s.ResourceActivity == ResourceActivity.Editing);
        }
        finally
        {
            // Only remove this test's keys; never flush or interrupt the shared Redis service.
            proxy.Reconnect();
            await CleanupPrefixAsync(observer, prefix);
        }
    }

    private static CollaborationRedisConnection CreateProductionConnection(string endpoint, string prefix) =>
        new(Options.Create(new DistributedCollaborationOptions
        {
            Enabled = true,
            ConnectionString = endpoint,
            KeyPrefix = prefix,
        }), new ConfigurationBuilder().Build(), NullLogger<CollaborationRedisConnection>.Instance);

    [Fact]
    public void Duplicate_Change_EventId_Is_Suppressed_By_Publisher()
    {
        BoundedEventIdDedupe dedupe = new(TimeSpan.FromMinutes(1));
        Assert.True(dedupe.TryObserve("same-event"));
        Assert.False(dedupe.TryObserve("same-event"));
    }

    private static async Task<ConnectionMultiplexer> ConnectRedisAsync()
    {
        try
        {
            ConnectionMultiplexer multiplexer = await ConnectionMultiplexer.ConnectAsync(
                "127.0.0.1:6379,abortConnect=false");
            await multiplexer.GetDatabase().PingAsync();
            return multiplexer;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("COL-08 integration tests require Redis at 127.0.0.1:6379.", ex);
        }
    }

    private static async Task CleanupPrefixAsync(ConnectionMultiplexer multiplexer, string prefix)
    {
        IServer server = multiplexer.GetServer(multiplexer.GetEndPoints().First());
        await foreach (RedisKey key in server.KeysAsync(pattern: prefix + "*"))
        {
            await multiplexer.GetDatabase().KeyDeleteAsync(key);
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 8000)
    {
        using PeriodicTimer timer = new(TimeSpan.FromMilliseconds(25));
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            _ = await timer.WaitForNextTickAsync();
        }

        Assert.Fail("Timed out waiting for cross-node SignalR event.");
    }

    private sealed class SharedRedisConnection : ICollaborationRedisConnection
    {
        private readonly IConnectionMultiplexer _multiplexer;

        public SharedRedisConnection(IConnectionMultiplexer multiplexer, string keyPrefix)
        {
            _multiplexer = multiplexer;
            KeyPrefix = keyPrefix;
            NodeId = "it-node-" + Guid.NewGuid().ToString("N")[..8];
        }

        public bool IsDistributedEnabled => true;
        public bool IsStoreReachable => _multiplexer.IsConnected;
        public string KeyPrefix { get; }
        public string NodeId { get; }
        public IDatabase? TryGetDatabase() => _multiplexer.GetDatabase();
        public IConnectionMultiplexer? TryGetMultiplexer() => _multiplexer;
    }

    private sealed class DistributedNode : IAsyncDisposable
    {
        private readonly IHost _host;
        private readonly TestServer _server;
        private readonly Guid _userKey;

        private DistributedNode(IHost host, TestServer server, Guid userKey)
        {
            _host = host;
            _server = server;
            _userKey = userKey;
            Services = host.Services;
        }

        public IServiceProvider Services { get; }

        public static async Task<DistributedNode> StartAsync(
            ICollaborationRedisConnection redis,
            Guid userKey,
            string displayName,
            string redisEndpoint = "127.0.0.1:6379,abortConnect=false")
        {
            PresenceOptions presence = new()
            {
                HeartbeatInterval = TimeSpan.FromSeconds(20),
                AwayAfter = TimeSpan.FromSeconds(60),
                SessionExpiresAfter = TimeSpan.FromSeconds(90),
                CleanupInterval = TimeSpan.FromSeconds(15),
            };

            IHostBuilder builder = new HostBuilder()
                .ConfigureWebHost(webBuilder =>
                {
                    webBuilder.UseTestServer();
                    webBuilder.ConfigureServices(services =>
                    {
                        services.AddLogging();
                        services.AddRouting();
                        services.AddSingleton(TimeProvider.System);
                        services.AddSingleton<IOptions<PresenceOptions>>(Options.Create(presence));
                        services.AddSingleton<IOptions<CollaborationPrivacyOptions>>(Options.Create(new CollaborationPrivacyOptions()));
                        services.AddSingleton<ICollaborationRedisConnection>(redis);
                        services.AddSingleton<IPresenceStore>(sp =>
                            new RedisPresenceStore(
                                sp.GetRequiredService<ICollaborationRedisConnection>(),
                                sp.GetRequiredService<IOptions<PresenceOptions>>(),
                                NullLogger<RedisPresenceStore>.Instance));
                        services.AddSingleton<IPresenceService, PresenceService>();
                        services.AddSingleton<ICollaborationResourceResolver, CollaborationResourceResolver>();
                        services.AddSingleton<ICollaborationResourceAuthorizationService, AllowAllResourceAuthorization>();
                        services.AddSingleton<IResourcePresenceService, ResourcePresenceService>();
                        services.AddSingleton<IEditingAwarenessService, EditingAwarenessService>();
                        services.AddSingleton<ICollaborationResourceRevisionResolver, FixedRevisionResolver>();
                        services.AddSingleton<IConflictDetectionService, ConflictDetectionService>();
                        services.AddSingleton<ICollaborationHubThrottle, NullCollaborationHubThrottle>();
                        services.AddSingleton<IPresenceChangePublisher, SignalRPresenceChangePublisher>();
                        services.AddSingleton<IResourcePresenceChangePublisher, SignalRResourcePresenceChangePublisher>();
                        services.AddSingleton<IEditingAwarenessChangePublisher, SignalREditingAwarenessChangePublisher>();
                        services.AddSingleton<IConflictChangePublisher, SignalRConflictChangePublisher>();
                        services.AddSingleton<ICollaborationRealtimeTransport, SignalRCollaborationRealtimeTransport>();
                        services.AddSingleton(new TestAuthOptions
                        {
                            Authenticate = true,
                            UserKey = userKey,
                            DisplayName = displayName,
                        });
                        services.AddAuthentication(options =>
                            {
                                options.DefaultAuthenticateScheme = "Test";
                                options.DefaultChallengeScheme = "Test";
                            })
                            .AddScheme<AuthenticationSchemeOptions, MultiUserTestAuthHandler>("Test", _ => { });
                        services.AddAuthorization(options =>
                        {
                            options.AddPolicy("BackOfficeAccess", policy => policy.RequireAuthenticatedUser());
                        });

                        services.AddSignalR().AddStackExchangeRedis(redisEndpoint, options =>
                        {
                            options.Configuration.AbortOnConnectFail = false;
                            options.Configuration.ChannelPrefix = RedisChannel.Literal(redis.KeyPrefix + "signalr:");
                        });
                    });

                    webBuilder.Configure(app =>
                    {
                        app.UseRouting();
                        app.UseAuthentication();
                        app.UseAuthorization();
                        app.UseEndpoints(endpoints =>
                        {
                            endpoints.MapHub<CollaborationHub>(CollaborationConstants.HubPath);
                        });
                    });
                });

            IHost host = await builder.StartAsync();
            return new DistributedNode(host, host.GetTestServer(), userKey);
        }

        public HubConnection CreateClient() =>
            new HubConnectionBuilder()
                .WithUrl(new Uri(_server.BaseAddress!, CollaborationConstants.HubPath.TrimStart('/')), options =>
                {
                    options.HttpMessageHandlerFactory = _ => _server.CreateHandler();
                    options.AccessTokenProvider = () => Task.FromResult<string?>("test-token");
                    options.Headers["X-Test-User"] = _userKey.ToString("D");
                })
                .Build();

        public async ValueTask DisposeAsync()
        {
            await _host.StopAsync();
            _host.Dispose();
        }
    }

    private sealed class AllowAllResourceAuthorization : ICollaborationResourceAuthorizationService
    {
        public Task<bool> CanAccessAsync(
            string userKey,
            CollaborationResource resource,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class FixedRevisionResolver : ICollaborationResourceRevisionResolver
    {
        public Task<ResourceRevision?> TryResolveAsync(
            CollaborationResource resource,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(ResourceRevision.TryCreate("1"));
    }

    private sealed class TestAuthOptions
    {
        public bool Authenticate { get; set; }
        public Guid UserKey { get; set; }
        public string DisplayName { get; set; } = "User";
    }

    private sealed class MultiUserTestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        private readonly TestAuthOptions _options;

        public MultiUserTestAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder,
            TestAuthOptions testOptions)
            : base(options, logger, encoder)
        {
            _options = testOptions;
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!_options.Authenticate)
            {
                return Task.FromResult(AuthenticateResult.Fail("Not authenticated."));
            }

            Guid userKey = _options.UserKey;
            if (Request.Headers.TryGetValue("X-Test-User", out Microsoft.Extensions.Primitives.StringValues header)
                && Guid.TryParse(header.ToString(), out Guid headerUser))
            {
                userKey = headerUser;
            }

            ClaimsIdentity identity = new(
                [
                    new Claim("sub", userKey.ToString("D")),
                    new Claim(ClaimTypes.Name, _options.DisplayName),
                ],
                Scheme.Name);
            ClaimsPrincipal principal = new(identity);
            return Task.FromResult(
                AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
        }
    }
}
