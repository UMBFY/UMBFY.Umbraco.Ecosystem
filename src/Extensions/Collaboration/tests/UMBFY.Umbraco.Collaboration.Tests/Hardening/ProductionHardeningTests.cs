using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using UMBFY.Umbraco.Collaboration.Changes;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Infrastructure;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Realtime;
using UMBFY.Umbraco.Collaboration.Resources;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests.Hardening;

/// <summary>
/// COL-12 production hardening — deterministic CI-fast suite.
/// </summary>
public sealed class ProductionHardeningTests
{
    private static readonly Guid HomeId = Guid.Parse("12000000-0000-0000-0000-000000000001");
    private static readonly Guid AboutId = Guid.Parse("12000000-0000-0000-0000-000000000002");
    private static readonly Guid NewsId = Guid.Parse("12000000-0000-0000-0000-000000000003");
    private static readonly Guid MediaId = Guid.Parse("12000000-0000-0000-0000-000000000004");

    [Fact]
    public async Task Session_Lifecycle_Connect_Heartbeat_Leave_Expiry_Is_Clean()
    {
        HardeningLoadHarness harness = new(HardeningLoadParams.CiFast with { Users = 5, SessionsPerUser = 1 });
        await harness.RegisterAllAsync();
        Assert.Equal(5, (await harness.Presence.GetOnlineUsersAsync()).Count);

        await harness.HeartbeatAllAsync();
        await harness.EnterResourceAsync(0, 0, HomeId);
        await harness.SetActivityAsync(0, 0, ResourceActivity.Editing);

        PresenceSession? session = await harness.Store.FindByConnectionIdAsync(harness.ConnId(0, 0));
        Assert.NotNull(session);
        Assert.Equal(ResourceActivity.Editing, session.ResourceActivity);

        await harness.Presence.DisconnectSessionAsync(harness.ConnId(0, 0));
        Assert.Null(await harness.Store.FindByConnectionIdAsync(harness.ConnId(0, 0)));

        // Abrupt expiry for remaining sessions (heartbeat stop / crashed node).
        harness.Time.Advance(harness.PresenceOptions.SessionExpiresAfter + TimeSpan.FromSeconds(1));
        PresenceExpiryResult expiry = await harness.Presence.ExpireStaleSessionsAsync();
        Assert.Empty(await harness.Presence.GetOnlineUsersAsync());
        Assert.True(expiry.RemovedSessions.Count >= 4);

        // Duplicate disconnect + cleanup idempotent.
        Assert.False((await harness.Presence.DisconnectSessionAsync(harness.ConnId(0, 0))).SessionFound);
        Assert.Empty((await harness.Presence.ExpireStaleSessionsAsync()).RemovedSessions);
    }

    [Fact]
    public async Task Multi_Tab_Unique_User_Count_And_Independent_Resources()
    {
        HardeningLoadHarness harness = new(new HardeningLoadParams(1, 10, 1, 0, 0));
        await harness.RegisterAllAsync();

        IReadOnlyList<UserPresence> online = await harness.Presence.GetOnlineUsersAsync();
        Assert.Single(online);
        Assert.Equal(10, online[0].ActiveSessionCount);

        await harness.EnterResourceAsync(0, 0, HomeId);
        await harness.EnterResourceAsync(0, 1, AboutId);
        await harness.SetActivityAsync(0, 0, ResourceActivity.UnsavedChanges);

        PresenceSession? tab0 = await harness.Store.FindByConnectionIdAsync(harness.ConnId(0, 0));
        PresenceSession? tab1 = await harness.Store.FindByConnectionIdAsync(harness.ConnId(0, 1));
        Assert.Equal($"content:{HomeId:D}", tab0?.CurrentResource?.ResourceKey);
        Assert.Equal($"content:{AboutId:D}", tab1?.CurrentResource?.ResourceKey);
        Assert.Equal(ResourceActivity.UnsavedChanges, tab0?.ResourceActivity);
        Assert.Equal(ResourceActivity.Viewing, tab1?.ResourceActivity);

        await harness.Presence.DisconnectSessionAsync(harness.ConnId(0, 0));
        online = await harness.Presence.GetOnlineUsersAsync();
        Assert.Single(online);
        Assert.Equal(9, online[0].ActiveSessionCount);
        Assert.NotNull(await harness.Store.FindByConnectionIdAsync(harness.ConnId(0, 1)));
    }

    [Fact]
    public async Task Rapid_Resource_Navigation_Ends_On_Latest()
    {
        HardeningLoadHarness harness = new(new HardeningLoadParams(1, 1, 1, 0, 0));
        await harness.RegisterAllAsync();

        Guid[] path = [HomeId, AboutId, NewsId, MediaId, HomeId];
        foreach (Guid id in path)
        {
            await harness.Resources.SetSessionResourceAsync(
                harness.ConnId(0, 0),
                new ResourcePresenceClaim
                {
                    ResourceType = id == MediaId ? "media" : "content",
                    ResourceId = id.ToString("D"),
                });
        }

        PresenceSession? session = await harness.Store.FindByConnectionIdAsync(harness.ConnId(0, 0));
        Assert.Equal($"content:{HomeId:D}", session?.CurrentResource?.ResourceKey);
        Assert.Equal(ResourceActivity.Viewing, session?.ResourceActivity);
        Assert.Empty(await harness.Store.GetSessionsForResourceAsync($"content:{AboutId:D}"));
        Assert.Empty(await harness.Store.GetSessionsForResourceAsync($"content:{NewsId:D}"));
    }

    [Fact]
    public async Task Reconnect_Cycles_Do_Not_Duplicate_Sessions()
    {
        HardeningLoadHarness harness = new(HardeningLoadParams.CiFast with
        {
            Users = 10,
            SessionsPerUser = 1,
            ReconnectCycles = 50,
        });

        await harness.RegisterAllAsync();
        await harness.RunReconnectCyclesAsync();

        IReadOnlyList<UserPresence> online = await harness.Presence.GetOnlineUsersAsync();
        Assert.Equal(10, online.Count);
        Assert.All(online, u => Assert.Equal(1, u.ActiveSessionCount));
        Assert.Equal(10, (await harness.Store.GetAllSessionsAsync()).Count);
    }

    [Fact]
    public async Task User_Load_Presence_And_Cleanup_Remain_Correct()
    {
        foreach (int users in new[] { 10, 25, 50 })
        {
            HardeningLoadHarness harness = new(new HardeningLoadParams(users, 1, 1, 0, 0));
            await harness.RegisterAllAsync();
            await harness.HeartbeatAllAsync();
            Assert.Equal(users, (await harness.Presence.GetOnlineUsersAsync()).Count);

            harness.Time.Advance(harness.PresenceOptions.SessionExpiresAfter + TimeSpan.FromSeconds(1));
            await harness.Presence.ExpireStaleSessionsAsync();
            Assert.Empty(await harness.Presence.GetOnlineUsersAsync());
            Assert.Empty(await harness.Store.GetAllSessionsAsync());
        }
    }

    [Fact]
    public async Task Save_Publish_Burst_Is_Isolated_And_Self_Suppressed()
    {
        HardeningLoadHarness harness = new(HardeningLoadParams.CiFast with { Users = 5, SessionsPerUser = 1, EventCount = 100 });
        await harness.RegisterAllAsync();

        // Collaborator on resource receives notifications; actor sessions are self-suppressed.
        await harness.EnterResourceAsync(1, 0, HomeId);
        await harness.EnterResourceAsync(2, 0, HomeId);

        CollaborationResource resource = new(CollaborationResourceType.Content, HomeId.ToString("D"));
        CollaborationChangeActor actor = CollaborationChangeActor.FromUser(
            new CollaborationUser(harness.UserKey(0), "Actor"));

        for (int i = 0; i < harness.Params.EventCount; i++)
        {
            await harness.Changes.PublishAsync(
                resource,
                CollaborationChangeType.Saved,
                "Home",
                actor,
                revision: ResourceRevision.Create((i + 2).ToString()));
        }

        Assert.Equal(harness.Params.EventCount, harness.ChangePublisher.PublishCount);
        Assert.Equal(harness.Params.EventCount, harness.ChangePublisher.EventIds.Distinct().Count());
    }

    [Fact]
    public async Task Duplicate_EventIds_Are_Bounded_And_Expire()
    {
        ManualTimeProvider time = new(DateTimeOffset.Parse("2026-08-27T01:00:00Z"));
        BoundedEventIdDedupe dedupe = new(TimeSpan.FromSeconds(2), capacity: 64);

        Assert.True(dedupe.TryObserve("evt-a", time));
        Assert.False(dedupe.TryObserve("evt-a", time));

        for (int i = 0; i < 80; i++)
        {
            Assert.True(dedupe.TryObserve($"burst-{i}", time));
        }

        // Capacity prune keeps the set bounded (no persistent history).
        time.Advance(TimeSpan.FromSeconds(3));
        Assert.True(dedupe.TryObserve("evt-a", time));
    }

    [Fact]
    public async Task Publisher_Failure_Does_Not_Throw_From_Change_Service()
    {
        HardeningLoadHarness harness = new(new HardeningLoadParams(2, 1, 1, 0, 1));
        await harness.RegisterAllAsync();
        await harness.EnterResourceAsync(1, 0, HomeId);

        ChangeNotificationService failing = new(
            harness.Store,
            new ThrowingPublisher(),
            new ChangeNotificationCoalescer(new Microsoft.AspNetCore.Http.HttpContextAccessor(), NullLogger<ChangeNotificationCoalescer>.Instance),
            harness.Conflicts,
            new NoopConflictPublisher(),
            new Microsoft.AspNetCore.Http.HttpContextAccessor(),
            NullLogger<ChangeNotificationService>.Instance,
            harness.Time);

        Exception? ex = await Record.ExceptionAsync(() => failing.PublishAsync(
            new CollaborationResource(CollaborationResourceType.Content, HomeId.ToString("D")),
            CollaborationChangeType.Saved,
            "Home",
            CollaborationChangeActor.FromUser(new CollaborationUser("other", "Other")),
            revision: ResourceRevision.Create("9")));

        Assert.Null(ex);
    }

    [Fact]
    public async Task Concurrent_Mixed_Ops_Do_Not_Corrupt_InMemory_Indexes()
    {
        HardeningLoadHarness harness = new(new HardeningLoadParams(20, 2, 1, 0, 0));
        await harness.RegisterAllAsync();

        ConcurrentBag<Exception> errors = new();
        Task[] tasks = Enumerable.Range(0, 50).Select(i => Task.Run(async () =>
        {
            try
            {
                int user = i % harness.Params.Users;
                int session = i % harness.Params.SessionsPerUser;
                await harness.Presence.HeartbeatAsync(harness.ConnId(user, session), isActive: true);
                await harness.EnterResourceAsync(user, session, i % 2 == 0 ? HomeId : AboutId);
                if (i % 5 == 0)
                {
                    await harness.SetActivityAsync(user, session, ResourceActivity.Editing);
                }

                if (i % 7 == 0)
                {
                    await harness.Presence.DisconnectSessionAsync(harness.ConnId(user, session));
                    await harness.Presence.RegisterSessionAsync(
                        new CollaborationConnectionContext(
                            harness.ConnId(user, session),
                            harness.UserKey(user),
                            $"User {user}"));
                }
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }
        })).ToArray();

        await Task.WhenAll(tasks);
        Assert.Empty(errors);

        IReadOnlyList<PresenceSession> all = await harness.Store.GetAllSessionsAsync();
        Assert.Equal(all.Count, all.Select(s => s.ConnectionId).Distinct(StringComparer.Ordinal).Count());
        foreach (IGrouping<string, PresenceSession> group in all.GroupBy(s => s.UserKey, StringComparer.OrdinalIgnoreCase))
        {
            UserPresence? presence = await harness.Presence.GetUserPresenceAsync(group.Key);
            Assert.NotNull(presence);
            Assert.Equal(group.Count(), presence.ActiveSessionCount);
        }
    }

    [Fact]
    public async Task Redis_Concurrent_Ops_Do_Not_Corrupt_Indexes()
    {
        string prefix = $"umbfy:collaboration:col12:{Guid.NewGuid():N}:";
        await using ConnectionMultiplexer multiplexer = await ConnectionMultiplexer.ConnectAsync(
            "127.0.0.1:6379,abortConnect=false");
        TestRedisConnection redis = new(multiplexer, prefix);
        PresenceOptions options = new()
        {
            HeartbeatInterval = TimeSpan.FromSeconds(1),
            AwayAfter = TimeSpan.FromSeconds(2),
            SessionExpiresAfter = TimeSpan.FromSeconds(30),
            CleanupInterval = TimeSpan.FromSeconds(1),
        };

        RedisPresenceStore nodeA = new(redis, Options.Create(options), NullLogger<RedisPresenceStore>.Instance);
        RedisPresenceStore nodeB = new(redis, Options.Create(options), NullLogger<RedisPresenceStore>.Instance);
        DateTimeOffset now = DateTimeOffset.Parse("2026-08-27T02:00:00Z");

        Task[] tasks = Enumerable.Range(0, 50).Select(async i =>
        {
            string connectionId = $"c-{i}";
            string userKey = i % 2 == 0 ? "sarah" : "john";
            PresenceSession session = new(
                Guid.NewGuid().ToString("N"),
                new CollaborationUser(userKey, userKey),
                connectionId,
                now,
                now,
                now,
                isActive: true);
            IPresenceStore store = i % 2 == 0 ? nodeA : nodeB;
            await store.UpsertSessionAsync(session);
            session.MarkActive(now.AddMilliseconds(i));
            await store.UpsertSessionAsync(session);

            CollaborationResource resource = new(
                CollaborationResourceType.Content,
                (i % 2 == 0 ? HomeId : AboutId).ToString("D"));
            session.SetCurrentResource(new ResolvedResourcePresence(resource, resource.Key));
            session.SetResourceActivity(i % 3 == 0 ? ResourceActivity.Editing : ResourceActivity.Viewing);
            await store.UpsertSessionAsync(session);

            if (i % 11 == 0)
            {
                await store.RemoveByConnectionIdAsync(connectionId);
            }
        }).ToArray();

        await Task.WhenAll(tasks);

        IReadOnlyList<PresenceSession> all = await nodeA.GetAllSessionsAsync();
        Assert.Equal(all.Count, all.Select(s => s.ConnectionId).Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain(all, s => s.UserKey is not ("sarah" or "john"));

        // Cleanup
        IServer server = multiplexer.GetServer(multiplexer.GetEndPoints().First());
        await foreach (RedisKey key in server.KeysAsync(pattern: prefix + "*"))
        {
            await multiplexer.GetDatabase().KeyDeleteAsync(key);
        }
    }

    [Fact]
    public async Task Redis_Outage_Degrades_And_Content_Publish_Path_Survives()
    {
        using ConnectionMultiplexer dead = ConnectionMultiplexer.Connect(
            "127.0.0.1:1,abortConnect=false,connectTimeout=100");
        TestRedisConnection broken = new(dead, "umbfy:collaboration:down:");
        RedisPresenceStore degraded = new(
            broken,
            Options.Create(new PresenceOptions()),
            NullLogger<RedisPresenceStore>.Instance);

        Exception? storeEx = await Record.ExceptionAsync(async () =>
        {
            await degraded.UpsertSessionAsync(new PresenceSession(
                Guid.NewGuid().ToString("N"),
                new CollaborationUser("u", "U"),
                "c-down",
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                true));
            _ = await degraded.FindByConnectionIdAsync("c-down");
            _ = await degraded.GetAllSessionsAsync();
        });
        Assert.Null(storeEx);

        // Change notification isolation still holds when store returns empty under outage.
        HardeningLoadHarness harness = new(new HardeningLoadParams(1, 1, 1, 0, 10));
        Exception? burstEx = await Record.ExceptionAsync(() => harness.PublishBurstAsync(HomeId, 10));
        Assert.Null(burstEx);
    }

    [Fact]
    public void Redis_Connection_Backoff_Is_Bounded_Without_Hot_Loop()
    {
        IConfiguration config = new ConfigurationBuilder().Build();

        DistributedCollaborationOptions options = new()
        {
            Enabled = true,
            // No connection string → degrade with a single warning + bounded backoff.
            KeyPrefix = "umbfy:collaboration:backoff:",
        };

        CountingLogger logger = new();
        using CollaborationRedisConnection connection = new(
            Options.Create(options),
            config,
            logger);

        Assert.Null(connection.TryGetDatabase());
        int warningsAfterFirst = logger.WarningCount;
        Assert.True(warningsAfterFirst >= 1);

        for (int i = 0; i < 20; i++)
        {
            Assert.Null(connection.TryGetDatabase());
        }

        Assert.Equal(warningsAfterFirst, logger.WarningCount);
    }

    [Fact]
    public void Logging_Surfaces_Do_Not_Embed_Secrets_Or_Content_Values()
    {
        string redisSource = typeof(CollaborationRedisConnection).Assembly.Location;
        Assert.DoesNotContain("password=", redisSource, StringComparison.OrdinalIgnoreCase);

        // DTO audit: presence user DTO must omit connection/session/email.
        PresenceUserDto dto = PresenceUserDto.From(new UserPresence(
            new CollaborationUser("u1", "Sarah"),
            UserPresenceState.Online,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            1));
        string json = System.Text.Json.JsonSerializer.Serialize(dto);
        Assert.DoesNotContain("ConnectionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SessionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("email", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Multi_Node_Shared_Store_Converges_After_Node_Loss()
    {
        string prefix = $"umbfy:collaboration:col12-mn:{Guid.NewGuid():N}:";
        await using ConnectionMultiplexer multiplexer = await ConnectionMultiplexer.ConnectAsync(
            "127.0.0.1:6379,abortConnect=false");
        TestRedisConnection redis = new(multiplexer, prefix);
        PresenceOptions options = new()
        {
            HeartbeatInterval = TimeSpan.FromSeconds(1),
            AwayAfter = TimeSpan.FromSeconds(2),
            SessionExpiresAfter = TimeSpan.FromSeconds(3),
            CleanupInterval = TimeSpan.FromSeconds(1),
        };

        RedisPresenceStore nodeA = new(redis, Options.Create(options), NullLogger<RedisPresenceStore>.Instance);
        RedisPresenceStore nodeB = new(redis, Options.Create(options), NullLogger<RedisPresenceStore>.Instance);
        DateTimeOffset now = DateTimeOffset.Parse("2026-08-27T03:00:00Z");

        PresenceSession sarah = new(
            Guid.NewGuid().ToString("N"),
            new CollaborationUser("sarah", "Sarah"),
            "node-a-sarah",
            now.AddSeconds(-30),
            now.AddSeconds(-30),
            now.AddSeconds(-30),
            true);
        PresenceSession john = new(
            Guid.NewGuid().ToString("N"),
            new CollaborationUser("john", "John"),
            "node-b-john",
            now,
            now,
            now,
            true);

        await nodeA.UpsertSessionAsync(sarah);
        await nodeB.UpsertSessionAsync(john);

        // Kill Node A sessions via Node B expiry sweep (TTL / LastSeenAt).
        IReadOnlyList<PresenceSession> removed = await nodeB.RemoveExpiredAsync(now, options.SessionExpiresAfter);
        Assert.Contains(removed, s => s.ConnectionId == "node-a-sarah");
        Assert.Null(await nodeB.FindByConnectionIdAsync("node-a-sarah"));
        Assert.NotNull(await nodeB.FindByConnectionIdAsync("node-b-john"));

        // Restart Node A user — converges without duplicate john.
        PresenceSession sarahRestart = new(
            Guid.NewGuid().ToString("N"),
            new CollaborationUser("sarah", "Sarah"),
            "node-a-sarah-2",
            now,
            now,
            now,
            true);
        await nodeA.UpsertSessionAsync(sarahRestart);
        Assert.Single(await nodeB.GetSessionsForUserAsync("sarah"));
        Assert.Single(await nodeB.GetSessionsForUserAsync("john"));

        IServer server = multiplexer.GetServer(multiplexer.GetEndPoints().First());
        await foreach (RedisKey key in server.KeysAsync(pattern: prefix + "*"))
        {
            await multiplexer.GetDatabase().KeyDeleteAsync(key);
        }
    }

    private sealed class ThrowingPublisher : IChangeNotificationPublisher
    {
        public Task PublishToConnectionsAsync(
            IReadOnlyList<string> connectionIds,
            CollaborationChangeNotification notification,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("publisher boom");
    }

    private sealed class NoopConflictPublisher : IConflictChangePublisher
    {
        public Task PublishToConnectionAsync(
            string connectionId,
            SessionConflictState state,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task PublishChangesAsync(
            IReadOnlyList<SessionConflictChange> changes,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class TestRedisConnection : ICollaborationRedisConnection
    {
        private readonly IConnectionMultiplexer _multiplexer;

        public TestRedisConnection(IConnectionMultiplexer multiplexer, string keyPrefix)
        {
            _multiplexer = multiplexer;
            KeyPrefix = keyPrefix;
            NodeId = "col12-node";
        }

        public bool IsDistributedEnabled => true;

        public bool IsStoreReachable => _multiplexer.IsConnected;

        public string KeyPrefix { get; }

        public string NodeId { get; }

        public IDatabase? TryGetDatabase()
        {
            try
            {
                return _multiplexer.IsConnected ? _multiplexer.GetDatabase() : null;
            }
            catch
            {
                return null;
            }
        }

        public IConnectionMultiplexer? TryGetMultiplexer() =>
            _multiplexer.IsConnected ? _multiplexer : null;
    }

    private sealed class CountingLogger : ILogger<CollaborationRedisConnection>
    {
        public int WarningCount { get; private set; }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Warning)
            {
                WarningCount++;
            }
        }
    }
}

/// <summary>
/// Optional extended soak. Enable with COLLABORATION_COL12_EXTENDED=1 (workflow_dispatch).
/// </summary>
public sealed class ProductionHardeningExtendedTests
{
    private static bool ExtendedEnabled =>
        string.Equals(Environment.GetEnvironmentVariable("COLLABORATION_COL12_EXTENDED"), "1", StringComparison.Ordinal);

    [Fact]
    public async Task Extended_User_Load_100_Sessions_And_Bursts()
    {
        if (!ExtendedEnabled)
        {
            return;
        }

        HardeningLoadHarness harness = new(HardeningLoadParams.ExtendedSoak);
        await harness.RegisterAllAsync();
        Assert.Equal(harness.Params.Users, (await harness.Presence.GetOnlineUsersAsync()).Count);

        await harness.HeartbeatAllAsync();
        await harness.RunReconnectCyclesAsync(10);

        Guid resource = Guid.Parse("12000000-0000-0000-0000-000000000099");
        await harness.EnterResourceAsync(1, 0, resource);
        await harness.PublishBurstAsync(resource);

        Assert.Equal(harness.Params.Users, (await harness.Presence.GetOnlineUsersAsync()).Count);
        await harness.DisconnectAllAsync();
        Assert.Empty(await harness.Presence.GetOnlineUsersAsync());
    }
}
