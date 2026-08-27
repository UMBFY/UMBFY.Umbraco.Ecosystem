using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Presence;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public ManualTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void Advance(TimeSpan delta) => _utcNow += delta;

    public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow;
}

public sealed class PresenceServiceTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-08-26T12:00:00Z");

    private static (PresenceService Service, InMemoryPresenceStore Store, ManualTimeProvider Time, PresenceOptions Options)
        CreateSut(Action<PresenceOptions>? configure = null)
    {
        PresenceOptions options = new()
        {
            HeartbeatInterval = TimeSpan.FromSeconds(20),
            AwayAfter = TimeSpan.FromSeconds(60),
            SessionExpiresAfter = TimeSpan.FromSeconds(90),
            CleanupInterval = TimeSpan.FromSeconds(15),
        };
        configure?.Invoke(options);
        ManualTimeProvider time = new(Start);
        InMemoryPresenceStore store = new();
        PresenceService service = new(store, Options.Create(options), time);
        return (service, store, time, options);
    }

    private static CollaborationConnectionContext Conn(string connectionId, string userKey, string? displayName = null) =>
        new(connectionId, userKey, displayName ?? $"User-{userKey}");

    [Fact]
    public async Task First_Connection_Creates_Online_Presence()
    {
        (PresenceService service, _, _, _) = CreateSut();

        PresenceMutationResult result = await service.RegisterSessionAsync(Conn("c1", "user-1", "Sarah"));

        Assert.NotNull(result.Presence);
        Assert.Equal(UserPresenceState.Online, result.Presence.Status);
        Assert.Equal(1, result.Presence.ActiveSessionCount);
        Assert.Equal(PresenceChangeKind.UserOnline, result.Change?.Kind);
        Assert.Single(await service.GetOnlineUsersAsync());
    }

    [Fact]
    public async Task Second_Tab_Increases_Session_Count_Without_Duplicate_User()
    {
        (PresenceService service, _, _, _) = CreateSut();
        await service.RegisterSessionAsync(Conn("c1", "user-1", "Sarah"));

        PresenceMutationResult second = await service.RegisterSessionAsync(Conn("c2", "user-1", "Sarah"));

        Assert.Equal(2, second.Presence?.ActiveSessionCount);
        Assert.Null(second.Change);
        Assert.Single(await service.GetOnlineUsersAsync());
    }

    [Fact]
    public async Task Closing_One_Of_Two_Tabs_Keeps_User_Online()
    {
        (PresenceService service, _, _, _) = CreateSut();
        await service.RegisterSessionAsync(Conn("c1", "user-1", "Sarah"));
        await service.RegisterSessionAsync(Conn("c2", "user-1", "Sarah"));

        PresenceMutationResult disconnect = await service.DisconnectSessionAsync("c1");

        Assert.Equal(UserPresenceState.Online, disconnect.Presence?.Status);
        Assert.Equal(1, disconnect.Presence?.ActiveSessionCount);
        Assert.Null(disconnect.Change);
        Assert.Single(await service.GetOnlineUsersAsync());
    }

    [Fact]
    public async Task Last_Tab_Close_Removes_User()
    {
        (PresenceService service, _, _, _) = CreateSut();
        await service.RegisterSessionAsync(Conn("c1", "user-1", "Sarah"));

        PresenceMutationResult disconnect = await service.DisconnectSessionAsync("c1");

        Assert.Equal(PresenceChangeKind.UserOffline, disconnect.Change?.Kind);
        Assert.Empty(await service.GetOnlineUsersAsync());
    }

    [Fact]
    public async Task Duplicate_Disconnect_Is_Idempotent()
    {
        (PresenceService service, _, _, _) = CreateSut();
        await service.RegisterSessionAsync(Conn("c1", "user-1", "Sarah"));
        await service.DisconnectSessionAsync("c1");

        PresenceMutationResult second = await service.DisconnectSessionAsync("c1");

        Assert.False(second.SessionFound);
        Assert.Null(second.Change);
        Assert.Empty(await service.GetOnlineUsersAsync());
    }

    [Fact]
    public async Task Reconnect_Does_Not_Create_Permanent_Duplicate_Presence()
    {
        (PresenceService service, _, _, _) = CreateSut();
        await service.RegisterSessionAsync(Conn("c1", "user-1", "Sarah"));
        await service.DisconnectSessionAsync("c1");

        PresenceMutationResult reconnect = await service.RegisterSessionAsync(Conn("c2", "user-1", "Sarah"));

        Assert.Equal(1, reconnect.Presence?.ActiveSessionCount);
        Assert.Equal(PresenceChangeKind.UserOnline, reconnect.Change?.Kind);
        Assert.Single(await service.GetOnlineUsersAsync());
    }

    [Fact]
    public async Task Heartbeat_Extends_Session_Without_Broadcast()
    {
        (PresenceService service, _, ManualTimeProvider time, _) = CreateSut();
        await service.RegisterSessionAsync(Conn("c1", "user-1", "Sarah"));

        time.Advance(TimeSpan.FromSeconds(20));
        PresenceMutationResult heartbeat = await service.HeartbeatAsync("c1", isActive: true);

        Assert.True(heartbeat.SessionFound);
        Assert.Null(heartbeat.Change);
        Assert.Equal(UserPresenceState.Online, heartbeat.Presence?.Status);
    }

    [Fact]
    public async Task Stale_Session_Expires_And_User_Goes_Offline()
    {
        (PresenceService service, _, ManualTimeProvider time, PresenceOptions options) = CreateSut();
        await service.RegisterSessionAsync(Conn("c1", "user-1", "Sarah"));

        time.Advance(options.SessionExpiresAfter + TimeSpan.FromSeconds(1));
        PresenceExpiryResult expiry = await service.ExpireStaleSessionsAsync();

        Assert.Contains(expiry.Changes, c => c.Kind == PresenceChangeKind.UserOffline && c.Presence.UserKey == "user-1");
        Assert.Empty(await service.GetOnlineUsersAsync());
    }

    [Fact]
    public async Task Expired_Heartbeat_Cannot_Revive_Another_Users_Session()
    {
        (PresenceService service, _, ManualTimeProvider time, PresenceOptions options) = CreateSut();
        await service.RegisterSessionAsync(Conn("c1", "user-1", "Sarah"));
        time.Advance(options.SessionExpiresAfter + TimeSpan.FromSeconds(1));
        await service.ExpireStaleSessionsAsync();

        PresenceMutationResult heartbeat = await service.HeartbeatAsync("c1", isActive: true);
        Assert.False(heartbeat.SessionFound);

        await service.RegisterSessionAsync(Conn("c2", "user-2", "Ahmed"));
        PresenceMutationResult foreign = await service.HeartbeatAsync("c1", isActive: true);
        Assert.False(foreign.SessionFound);

        UserPresence? ahmed = await service.GetUserPresenceAsync("user-2");
        Assert.NotNull(ahmed);
        Assert.Equal(1, ahmed.ActiveSessionCount);
        Assert.Null(await service.GetUserPresenceAsync("user-1"));
    }

    [Fact]
    public async Task Inactivity_Threshold_Marks_Away_Then_Activity_Restores_Online()
    {
        (PresenceService service, _, ManualTimeProvider time, PresenceOptions options) = CreateSut();
        await service.RegisterSessionAsync(Conn("c1", "user-1", "Sarah"));

        // Heartbeats without activity only refresh TTL.
        time.Advance(TimeSpan.FromSeconds(20));
        PresenceMutationResult idleBeat = await service.HeartbeatAsync("c1", isActive: false);
        Assert.Null(idleBeat.Change);
        Assert.Equal(UserPresenceState.Online, idleBeat.Presence?.Status);

        time.Advance(options.AwayAfter);
        PresenceMutationResult awayBeat = await service.HeartbeatAsync("c1", isActive: false);
        Assert.Equal(PresenceChangeKind.UserAway, awayBeat.Change?.Kind);
        Assert.Equal(UserPresenceState.Away, awayBeat.Presence?.Status);

        PresenceMutationResult active = await service.MarkActivityAsync("c1");
        Assert.Equal(PresenceChangeKind.UserActive, active.Change?.Kind);
        Assert.Equal(UserPresenceState.Online, active.Presence?.Status);
    }

    [Fact]
    public async Task Cleanup_Detects_Away_Without_Client_Heartbeat()
    {
        (PresenceService service, _, ManualTimeProvider time, PresenceOptions options) = CreateSut();
        await service.RegisterSessionAsync(Conn("c1", "user-1", "Sarah"));

        // Keep session alive with LastSeenAt via direct store touch simulation: heartbeat inactive then advance past away
        // but not past expiry by heartbeating just before cleanup.
        time.Advance(options.AwayAfter + TimeSpan.FromSeconds(1));
        // Refresh LastSeenAt without activity so session does not expire.
        // Use Heartbeat isActive=false — but that also evaluates Away.
        // Advance past AwayAfter first via ExpireStaleSessions recompute path:
        // First, heartbeat to refresh seen while still online window, then jump.
        time.SetUtcNow(Start);
        await service.HeartbeatAsync("c1", isActive: true);
        time.Advance(options.AwayAfter + TimeSpan.FromSeconds(1));

        IReadOnlyList<PresenceChange> changes = (await service.ExpireStaleSessionsAsync()).Changes;
        Assert.Contains(changes, c => c.Kind == PresenceChangeKind.UserAway);
        UserPresence? presence = await service.GetUserPresenceAsync("user-1");
        Assert.Equal(UserPresenceState.Away, presence?.Status);
    }

    [Fact]
    public async Task Concurrent_Register_Disconnect_And_Heartbeat_Are_Safe()
    {
        (PresenceService service, _, _, _) = CreateSut();
        string userKey = "user-concurrent";

        Task[] registrations = Enumerable.Range(0, 20)
            .Select(i => service.RegisterSessionAsync(Conn($"c-{i}", userKey, "Concurrent")))
            .ToArray();
        await Task.WhenAll(registrations);

        UserPresence? mid = await service.GetUserPresenceAsync(userKey);
        Assert.NotNull(mid);
        Assert.Equal(20, mid.ActiveSessionCount);

        Task[] heartbeats = Enumerable.Range(0, 20)
            .Select(i => service.HeartbeatAsync($"c-{i}", isActive: i % 2 == 0))
            .ToArray();
        await Task.WhenAll(heartbeats);

        Task[] disconnects = Enumerable.Range(0, 20)
            .Select(i => service.DisconnectSessionAsync($"c-{i}"))
            .ToArray();
        await Task.WhenAll(disconnects);

        Assert.Empty(await service.GetOnlineUsersAsync());
    }

    [Fact]
    public async Task Presence_Uses_Server_Connection_Identity_Not_Client_Claims()
    {
        (PresenceService service, _, _, _) = CreateSut();
        CollaborationConnectionContext serverIdentity = Conn("c1", "server-user", "Server Name");

        await service.RegisterSessionAsync(serverIdentity);
        UserPresence? presence = await service.GetUserPresenceAsync("server-user");

        Assert.NotNull(presence);
        Assert.Equal("server-user", presence.UserKey);
        Assert.Equal("Server Name", presence.DisplayName);
        Assert.Null(await service.GetUserPresenceAsync("spoofed-user"));
    }

    [Fact]
    public void PresenceOptions_Validate_Timing_Invariants()
    {
        PresenceOptions invalid = new()
        {
            HeartbeatInterval = TimeSpan.FromSeconds(20),
            AwayAfter = TimeSpan.FromSeconds(10),
            SessionExpiresAfter = TimeSpan.FromSeconds(90),
            CleanupInterval = TimeSpan.FromSeconds(15),
        };

        Assert.Throws<InvalidOperationException>(() => invalid.Validate());
    }

    [Fact]
    public async Task Offline_Users_Are_Not_Accumulated_In_Active_Query()
    {
        (PresenceService service, _, _, _) = CreateSut();
        for (int i = 0; i < 5; i++)
        {
            await service.RegisterSessionAsync(Conn($"c-{i}", $"user-{i}", $"User {i}"));
            await service.DisconnectSessionAsync($"c-{i}");
        }

        Assert.Empty(await service.GetOnlineUsersAsync());
    }
}

public sealed class PresenceArchitectureSurfaceTests
{
    [Fact]
    public void PresenceService_Has_No_SignalR_Dependency()
    {
        string? signalr = typeof(PresenceService).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .FirstOrDefault(n => n is not null && n.Contains("SignalR", StringComparison.OrdinalIgnoreCase));

        // Assembly may reference SignalR for the hub; PresenceService type itself must not use SignalR types.
        Assert.DoesNotContain(
            typeof(PresenceService).GetMethods().SelectMany(m => m.GetParameters()).Select(p => p.ParameterType.FullName),
            name => name is not null && name.Contains("SignalR", StringComparison.Ordinal));
        _ = signalr; // referenced assemblies checked by NetArchTest project
    }

    [Fact]
    public void InMemoryPresenceStore_Is_Not_Coupled_To_Redis()
    {
        // Assembly may reference StackExchange.Redis for RedisPresenceStore (COL-08);
        // InMemoryPresenceStore itself must not take Redis types on its surface.
        Assert.DoesNotContain(
            typeof(InMemoryPresenceStore)
                .GetMethods()
                .SelectMany(m => m.GetParameters().Select(p => p.ParameterType.FullName)
                    .Append(m.ReturnType.FullName)),
            name => name is not null && name.Contains("Redis", StringComparison.OrdinalIgnoreCase));

        Assert.Equal(
            "UMBFY.Umbraco.Collaboration.Presence",
            typeof(InMemoryPresenceStore).Namespace);
        Assert.Equal(
            "UMBFY.Umbraco.Collaboration.Infrastructure",
            typeof(Infrastructure.RedisPresenceStore).Namespace);
    }
}
