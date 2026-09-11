using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Infrastructure;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

/// <summary>
/// Real Redis integration for COL-08. Requires redis on 127.0.0.1:6379.
/// </summary>
public sealed class RedisPresenceStoreTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-08-26T12:00:00Z");

    private readonly string _prefix = $"umbfy:collaboration:test:{Guid.NewGuid():N}:";
    private ConnectionMultiplexer? _multiplexer;
    private TestRedisConnection? _connection;
    private RedisPresenceStore? _store;
    private PresenceOptions _options = new()
    {
        HeartbeatInterval = TimeSpan.FromSeconds(1),
        AwayAfter = TimeSpan.FromSeconds(2),
        SessionExpiresAfter = TimeSpan.FromSeconds(3),
        CleanupInterval = TimeSpan.FromSeconds(1),
    };

    public async Task InitializeAsync()
    {
        try
        {
            _multiplexer = await ConnectionMultiplexer.ConnectAsync("127.0.0.1:6379,abortConnect=false");
            if (!_multiplexer.IsConnected)
            {
                throw new InvalidOperationException("Redis is not connected.");
            }

            await _multiplexer.GetDatabase().PingAsync();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "COL-08 Redis tests require a local Redis at 127.0.0.1:6379.",
                ex);
        }

        _connection = new TestRedisConnection(_multiplexer, _prefix);
        _store = new RedisPresenceStore(
            _connection,
            Options.Create(_options),
            NullLogger<RedisPresenceStore>.Instance);
    }

    public async Task DisposeAsync()
    {
        if (_multiplexer is not null)
        {
            IServer server = _multiplexer.GetServer(_multiplexer.GetEndPoints().First());
            await foreach (RedisKey key in server.KeysAsync(pattern: _prefix + "*"))
            {
                await _multiplexer.GetDatabase().KeyDeleteAsync(key);
            }

            await _multiplexer.CloseAsync();
            _multiplexer.Dispose();
        }
    }

    private RedisPresenceStore Store => _store ?? throw new InvalidOperationException("Store not initialized.");

    private static PresenceSession CreateSession(
        string connectionId,
        string userKey,
        string displayName,
        DateTimeOffset? at = null,
        bool isActive = true)
    {
        DateTimeOffset now = at ?? Start;
        return new PresenceSession(
            Guid.NewGuid().ToString("N"),
            new CollaborationUser(userKey, displayName),
            connectionId,
            now,
            now,
            now,
            isActive);
    }

    [Fact]
    public async Task Register_Get_Heartbeat_And_Remove_Session()
    {
        PresenceSession session = CreateSession("c-a", "sarah", "Sarah");
        await Store.UpsertSessionAsync(session);

        PresenceSession? found = await Store.FindByConnectionIdAsync("c-a");
        Assert.NotNull(found);
        Assert.Equal("sarah", found.UserKey);
        Assert.Equal(session.SessionId, found.SessionId);

        found.MarkActive(Start.AddSeconds(1));
        await Store.UpsertSessionAsync(found);

        PresenceSession? afterHeartbeat = await Store.FindByConnectionIdAsync("c-a");
        Assert.NotNull(afterHeartbeat);
        Assert.Equal(Start.AddSeconds(1), afterHeartbeat.LastSeenAt);

        PresenceSession? removed = await Store.RemoveByConnectionIdAsync("c-a");
        Assert.NotNull(removed);
        Assert.Null(await Store.FindByConnectionIdAsync("c-a"));
        Assert.Null(await Store.RemoveByConnectionIdAsync("c-a"));
    }

    [Fact]
    public async Task Resource_And_Activity_And_Conflict_State_RoundTrip()
    {
        PresenceSession session = CreateSession("c-res", "sarah", "Sarah");
        CollaborationResource resource = new(CollaborationResourceType.Content, Guid.NewGuid().ToString("D"));
        session.SetCurrentResource(new ResolvedResourcePresence(resource, "About Us"));
        session.SetResourceActivity(ResourceActivity.Editing);
        session.CaptureBaseline(ResourceRevision.Create("42"));
        session.ApplyConflictEvaluation(ResourceRevision.Create("43"));
        await Store.UpsertSessionAsync(session);

        PresenceSession? loaded = await Store.FindByConnectionIdAsync("c-res");
        Assert.NotNull(loaded);
        Assert.Equal(resource.Key, loaded.CurrentResource?.ResourceKey);
        Assert.Equal("About Us", loaded.CurrentResource?.DisplayName);
        Assert.Equal(ResourceActivity.Editing, loaded.ResourceActivity);
        Assert.Equal("42", loaded.BaselineRevision?.Value);
        Assert.Equal(ConflictState.RemoteChangeAvailable, loaded.ConflictState);

        IReadOnlyList<PresenceSession> byResource = await Store.GetSessionsForResourceAsync(resource.Key);
        Assert.Contains(byResource, s => s.ConnectionId == "c-res");
    }

    [Fact]
    public async Task MultiTab_Same_User_Preserved_And_Aggregation_Indexes()
    {
        PresenceSession tab1 = CreateSession("tab-1", "sarah", "Sarah");
        PresenceSession tab2 = CreateSession("tab-2", "sarah", "Sarah");
        await Store.UpsertSessionAsync(tab1);
        await Store.UpsertSessionAsync(tab2);

        IReadOnlyList<PresenceSession> sessions = await Store.GetSessionsForUserAsync("sarah");
        Assert.Equal(2, sessions.Count);

        await Store.RemoveByConnectionIdAsync("tab-1");
        sessions = await Store.GetSessionsForUserAsync("sarah");
        Assert.Single(sessions);
        Assert.Equal("tab-2", sessions[0].ConnectionId);
    }

    [Fact]
    public async Task MultiNode_Shared_Store_Sees_Consistent_State()
    {
        RedisPresenceStore nodeA = Store;
        RedisPresenceStore nodeB = new(
            _connection!,
            Options.Create(_options),
            NullLogger<RedisPresenceStore>.Instance);

        PresenceSession sarah = CreateSession("node-a-sarah", "sarah", "Sarah");
        PresenceSession john = CreateSession("node-b-john", "john", "John");
        await nodeA.UpsertSessionAsync(sarah);
        await nodeB.UpsertSessionAsync(john);

        Assert.NotNull(await nodeB.FindByConnectionIdAsync("node-a-sarah"));
        Assert.NotNull(await nodeA.FindByConnectionIdAsync("node-b-john"));

        CollaborationResource about = new(CollaborationResourceType.Content, Guid.NewGuid().ToString("D"));
        sarah.SetCurrentResource(new ResolvedResourcePresence(about, "About Us"));
        sarah.SetResourceActivity(ResourceActivity.UnsavedChanges);
        await nodeA.UpsertSessionAsync(sarah);

        PresenceSession? observed = await nodeB.FindByConnectionIdAsync("node-a-sarah");
        Assert.NotNull(observed);
        Assert.Equal(about.Key, observed.CurrentResource?.ResourceKey);
        Assert.Equal(ResourceActivity.UnsavedChanges, observed.ResourceActivity);

        IReadOnlyList<PresenceSession> onAbout = await nodeB.GetSessionsForResourceAsync(about.Key);
        Assert.Contains(onAbout, s => s.UserKey == "sarah");
    }

    [Fact]
    public async Task Logical_Expiry_Removes_Session_Without_Ghost()
    {
        PresenceSession session = CreateSession("expiring", "ghost", "Ghost", Start);
        await Store.UpsertSessionAsync(session);

        IReadOnlyList<PresenceSession> removed = await Store.RemoveExpiredAsync(
            Start.AddSeconds(10),
            _options.SessionExpiresAfter);

        Assert.Contains(removed, s => s.ConnectionId == "expiring");
        Assert.Null(await Store.FindByConnectionIdAsync("expiring"));
        Assert.Empty(await Store.GetSessionsForUserAsync("ghost"));
    }

    [Fact]
    public async Task Ownership_Rejects_UserKey_Mutation_For_Existing_Connection()
    {
        PresenceSession sarah = CreateSession("owned", "sarah", "Sarah");
        await Store.UpsertSessionAsync(sarah);

        PresenceSession forged = CreateSession("owned", "attacker", "Attacker");
        await Store.UpsertSessionAsync(forged);

        PresenceSession? remaining = await Store.FindByConnectionIdAsync("owned");
        Assert.NotNull(remaining);
        Assert.Equal("sarah", remaining.UserKey);
        Assert.Empty(await Store.GetSessionsForUserAsync("attacker"));
    }

    [Fact]
    public async Task Concurrent_Heartbeats_Do_Not_Delete_Other_Sessions()
    {
        PresenceSession a = CreateSession("hb-a", "sarah", "Sarah");
        PresenceSession b = CreateSession("hb-b", "sarah", "Sarah");
        await Store.UpsertSessionAsync(a);
        await Store.UpsertSessionAsync(b);

        Task[] tasks = Enumerable.Range(0, 20).Select(async i =>
        {
            PresenceSession? session = await Store.FindByConnectionIdAsync(i % 2 == 0 ? "hb-a" : "hb-b");
            Assert.NotNull(session);
            session.MarkActive(Start.AddMilliseconds(i));
            await Store.UpsertSessionAsync(session);
        }).ToArray();

        await Task.WhenAll(tasks);

        Assert.Equal(2, (await Store.GetSessionsForUserAsync("sarah")).Count);
        Assert.NotNull(await Store.FindByConnectionIdAsync("hb-a"));
        Assert.NotNull(await Store.FindByConnectionIdAsync("hb-b"));
    }

    [Fact]
    public async Task Redis_Unavailable_Degrades_Without_Throwing()
    {
        using ConnectionMultiplexer dead = ConnectionMultiplexer.Connect(
            "127.0.0.1:1,abortConnect=false,connectTimeout=100");
        TestRedisConnection broken = new(dead, _prefix + "down:");
        RedisPresenceStore degraded = new(
            broken,
            Options.Create(_options),
            NullLogger<RedisPresenceStore>.Instance);

        PresenceSession session = CreateSession("down", "sarah", "Sarah");
        await degraded.UpsertSessionAsync(session);
        Assert.Null(await degraded.FindByConnectionIdAsync("down"));
        Assert.Empty(await degraded.GetAllSessionsAsync());
        Assert.Null(await degraded.RemoveByConnectionIdAsync("down"));
        Assert.Empty(await degraded.RemoveExpiredAsync(Start, _options.SessionExpiresAfter));
    }

    [Fact]
    public void BoundedEventIdDedupe_Suppresses_Duplicates_Within_Ttl()
    {
        BoundedEventIdDedupe dedupe = new(TimeSpan.FromMinutes(1), capacity: 32);
        Assert.True(dedupe.TryObserve("evt-1"));
        Assert.False(dedupe.TryObserve("evt-1"));
        Assert.True(dedupe.TryObserve("evt-2"));
    }

    private sealed class TestRedisConnection : ICollaborationRedisConnection
    {
        private readonly IConnectionMultiplexer _multiplexer;

        public TestRedisConnection(IConnectionMultiplexer multiplexer, string keyPrefix)
        {
            _multiplexer = multiplexer;
            KeyPrefix = keyPrefix;
            NodeId = "test-node";
        }

        public bool IsDistributedEnabled => true;

        public bool IsStoreReachable => _multiplexer.IsConnected;

        public string KeyPrefix { get; }

        public string NodeId { get; }

        public IDatabase? TryGetDatabase() => _multiplexer.GetDatabase();

        public IConnectionMultiplexer? TryGetMultiplexer() => _multiplexer;
    }
}
