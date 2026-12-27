using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Conflicts;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Realtime;
using UMBFY.Umbraco.Collaboration.Resources;
using UMBFY.Umbraco.Collaboration.Services;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.IntegrationTests;

public sealed class CollaborationHubIntegrationTests
{
    private static readonly Guid AuthenticatedUserKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    [Fact]
    public async Task Anonymous_Connection_IsRejected()
    {
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: false);
        HubConnection connection = host.CreateClientConnection(includeAccessToken: false);
        await Assert.ThrowsAnyAsync<Exception>(() => connection.StartAsync());
        Assert.NotEqual(HubConnectionState.Connected, connection.State);
        await connection.DisposeAsync();
    }

    [Fact]
    public async Task Authenticated_Connection_IsAccepted_AndIdentityIsServerDerived()
    {
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: true);
        await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);
        await connection.StartAsync();
        Assert.Equal(HubConnectionState.Connected, connection.State);

        TransportPingAck ack = await connection.InvokeAsync<TransportPingAck>(
            "Ping",
            new TransportPingRequest
            {
                ClientNonce = "nonce-1",
                ClaimedUserKey = Guid.NewGuid().ToString("D"),
            });

        Assert.Equal(AuthenticatedUserKey.ToString("D"), ack.UserKey);
        Assert.True(ack.IgnoredClaimedUserKey);
        Assert.Equal("nonce-1", ack.ClientNonce);
        Assert.False(string.IsNullOrWhiteSpace(ack.ConnectionId));
    }

    [Fact]
    public async Task Transport_Registration_TracksActiveConnections()
    {
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: true);
        ICollaborationRealtimeTransport transport = host.Services.GetRequiredService<ICollaborationRealtimeTransport>();
        Assert.Equal(0, transport.ActiveConnectionCount);

        for (int cycle = 0; cycle < 25; cycle++)
        {
            await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);
            await connection.StartAsync();

            // StartAsync can complete before Hub.OnConnectedAsync finishes transport registration.
            await WaitForActiveConnectionCountAsync(
                transport,
                expected: 1,
                timeout: TimeSpan.FromSeconds(2),
                detail: $"connect cycle {cycle + 1}/25");
            Assert.True(transport.IsConnected);

            TransportPingAck ack = await connection.InvokeAsync<TransportPingAck>(
                "Ping",
                new TransportPingRequest { ClientNonce = $"disconnect-probe-{cycle}" });
            Assert.False(string.IsNullOrWhiteSpace(ack.ConnectionId));

            // TestServer does not reliably raise Hub.OnDisconnectedAsync on client Stop/Dispose.
            // Drive the same hub disconnect path against the live transport registration.
            CollaborationHub hub = ActivatorUtilities.CreateInstance<CollaborationHub>(host.Services);
            hub.Context = new DisconnectHubCallerContext(ack.ConnectionId);
            await hub.OnDisconnectedAsync(null);
            await connection.StopAsync();

            await WaitForActiveConnectionCountAsync(
                transport,
                expected: 0,
                timeout: TimeSpan.FromSeconds(2),
                detail: $"disconnect cycle {cycle + 1}/25");
        }

        Assert.False(transport.IsConnected);
    }

    private static async Task WaitForActiveConnectionCountAsync(
        ICollaborationRealtimeTransport transport,
        int expected,
        TimeSpan timeout,
        string? detail = null)
    {
        TimeProvider time = TimeProvider.System;
        long deadline = time.GetTimestamp() + (long)(timeout.TotalSeconds * time.TimestampFrequency);
        int observed = transport.ActiveConnectionCount;
        while (observed != expected && time.GetTimestamp() < deadline)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(25), time).ConfigureAwait(false);
            observed = transport.ActiveConnectionCount;
        }

        string suffix = string.IsNullOrWhiteSpace(detail) ? string.Empty : $" ({detail})";
        Assert.True(
            observed == expected,
            $"ActiveConnectionCount did not converge to {expected} within {timeout.TotalSeconds:0.#}s (last observed: {observed}){suffix}.");
    }

    private sealed class DisconnectHubCallerContext : HubCallerContext
    {
        private readonly CancellationTokenSource _cts = new();

        public DisconnectHubCallerContext(string connectionId) => ConnectionId = connectionId;

        public override string ConnectionId { get; }

        public override string? UserIdentifier => null;

        // Anonymous principal: proves cleanup no longer depends on TryCreate succeeding.
        public override ClaimsPrincipal User { get; } = new(new ClaimsIdentity());

        public override IDictionary<object, object?> Items { get; } =
            new System.Collections.Concurrent.ConcurrentDictionary<object, object?>();

        public override Microsoft.AspNetCore.Http.Features.IFeatureCollection Features { get; } =
            new Microsoft.AspNetCore.Http.Features.FeatureCollection();

        public override CancellationToken ConnectionAborted => _cts.Token;

        public override void Abort() => _cts.Cancel();
    }

    [Fact]
    public async Task Authenticated_Connection_Registers_Presence_And_Returns_Snapshot()
    {
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: true);
        await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);

        TaskCompletionSource<PresenceUserDto[]> snapshotTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<PresenceUserDto[]>("PresenceSnapshot", users => snapshotTcs.TrySetResult(users));

        await connection.StartAsync();

        PresenceUserDto[] pushed = await snapshotTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Contains(pushed, u => u.UserKey == AuthenticatedUserKey.ToString("D"));

        PresenceSnapshotDto snapshot = await connection.InvokeAsync<PresenceSnapshotDto>("GetPresenceSnapshot");
        Assert.Contains(snapshot.Users, u => u.UserKey == AuthenticatedUserKey.ToString("D") && u.Status == "Online");
    }

    [Fact]
    public async Task Heartbeat_Ignores_Claimed_UserKey_And_Does_Not_Spam_Unchanged_Broadcasts()
    {
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: true);
        await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);

        int changeCount = 0;
        connection.On<PresenceChangeDto>("PresenceChanged", _ => Interlocked.Increment(ref changeCount));

        await connection.StartAsync();
        await Task.Delay(50);
        int afterConnect = Volatile.Read(ref changeCount);

        PresenceHeartbeatAck ack = await connection.InvokeAsync<PresenceHeartbeatAck>(
            "Heartbeat",
            new PresenceHeartbeatRequest
            {
                IsActive = true,
                ClaimedUserKey = Guid.NewGuid().ToString("D"),
            });

        Assert.Equal(AuthenticatedUserKey.ToString("D"), ack.UserKey);
        Assert.True(ack.IgnoredClaimedUserKey);
        Assert.False(ack.Changed);
        Assert.Equal("Online", ack.Status);

        await connection.InvokeAsync<PresenceHeartbeatAck>("Heartbeat", new PresenceHeartbeatRequest { IsActive = true });
        await Task.Delay(50);

        Assert.Equal(afterConnect, Volatile.Read(ref changeCount));
    }

    [Fact]
    public async Task Second_Connection_Same_User_Aggregates_Sessions()
    {
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: true);
        await using HubConnection first = host.CreateClientConnection(includeAccessToken: true);
        await using HubConnection second = host.CreateClientConnection(includeAccessToken: true);

        await first.StartAsync();
        await second.StartAsync();

        PresenceSnapshotDto snapshot = await first.InvokeAsync<PresenceSnapshotDto>("GetPresenceSnapshot");
        PresenceUserDto self = Assert.Single(snapshot.Users, u => u.UserKey == AuthenticatedUserKey.ToString("D"));
        Assert.Equal(2, self.ActiveSessionCount);
    }

    [Fact]
    public async Task SetCurrentResource_Returns_Snapshot_And_Ignores_Impersonation_And_DisplayName()
    {
        Guid contentId = Guid.Parse("15f00000-0000-0000-0000-000000000001");
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: true);
        await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);

        int resourceChanges = 0;
        connection.On<ResourcePresenceChangeDto>("ResourcePresenceChanged", _ => Interlocked.Increment(ref resourceChanges));

        await connection.StartAsync();

        SetResourceAck ack = await connection.InvokeAsync<SetResourceAck>(
            "SetCurrentResource",
            new SetResourceRequest
            {
                ResourceType = "content",
                ResourceId = contentId.ToString("D"),
                ClaimedDisplayName = "Injected",
                ClaimedUserKey = Guid.NewGuid().ToString("D"),
            });

        Assert.True(ack.Accepted);
        Assert.True(ack.IgnoredClaimedUserKey);
        Assert.NotNull(ack.Snapshot);
        Assert.Equal($"content:{contentId:D}", ack.Snapshot.Resource.ResourceKey);
        Assert.Equal("Content", ack.Snapshot.Resource.DisplayName);
        Assert.Contains(ack.Snapshot.Users, u => u.UserKey == AuthenticatedUserKey.ToString("D"));

        SetResourceAck duplicate = await connection.InvokeAsync<SetResourceAck>(
            "SetCurrentResource",
            new SetResourceRequest
            {
                ResourceType = "content",
                ResourceId = contentId.ToString("D"),
            });
        Assert.True(duplicate.Accepted);
        Assert.False(duplicate.Changed);

        ResourcePresenceSnapshotDto snapshot = await connection.InvokeAsync<ResourcePresenceSnapshotDto>(
            "GetResourcePresenceSnapshot",
            $"content:{contentId:D}");
        Assert.Single(snapshot.Users);

        await Task.Delay(50);
        Assert.True(Volatile.Read(ref resourceChanges) >= 1);
    }

    [Fact]
    public async Task Invalid_Resource_Claim_Is_Rejected()
    {
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: true);
        await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);
        await connection.StartAsync();

        SetResourceAck ack = await connection.InvokeAsync<SetResourceAck>(
            "SetCurrentResource",
            new SetResourceRequest
            {
                ResourceType = "content",
                ResourceId = "not-a-guid",
            });

        Assert.False(ack.Accepted);
        Assert.False(string.IsNullOrWhiteSpace(ack.Error));
    }

    [Fact]
    public async Task SetActivity_Requires_Resource_Ignores_Impersonation_And_Does_Not_Spam()
    {
        Guid contentId = Guid.Parse("15f00000-0000-0000-0000-000000000001");
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(authenticate: true);
        await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);

        int activityChanges = 0;
        connection.On<ResourceActivityChangeDto>("ResourceActivityChanged", _ => Interlocked.Increment(ref activityChanges));

        await connection.StartAsync();

        SetActivityAck rejected = await connection.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest { Activity = "Editing" });
        Assert.False(rejected.Accepted);

        await connection.InvokeAsync<SetResourceAck>(
            "SetCurrentResource",
            new SetResourceRequest
            {
                ResourceType = "content",
                ResourceId = contentId.ToString("D"),
            });

        SetActivityAck editing = await connection.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest
            {
                Activity = "Editing",
                ClaimedUserKey = Guid.NewGuid().ToString("D"),
            });
        Assert.True(editing.Accepted);
        Assert.True(editing.IgnoredClaimedUserKey);
        Assert.True(editing.Changed);
        Assert.NotNull(editing.Snapshot);
        Assert.Contains(
            editing.Snapshot!.Collaborators,
            c => c.UserKey == AuthenticatedUserKey.ToString("D") && c.Activity == "Editing");

        SetActivityAck duplicate = await connection.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest { Activity = "Editing" });
        Assert.True(duplicate.Accepted);
        Assert.False(duplicate.Changed);

        SetActivityAck unsaved = await connection.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest { Activity = "UnsavedChanges" });
        Assert.True(unsaved.Accepted);
        Assert.True(unsaved.Changed);

        ResourceAwarenessSnapshotDto awareness = await connection.InvokeAsync<ResourceAwarenessSnapshotDto>(
            "GetResourceAwareness",
            $"content:{contentId:D}");
        Assert.Contains(awareness.Collaborators, c => c.Activity == "UnsavedChanges" && c.HasUnsavedChanges);

        SetActivityAck invalid = await connection.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest { Activity = "Saving" });
        Assert.False(invalid.Accepted);

        await Task.Delay(50);
        Assert.True(Volatile.Read(ref activityChanges) >= 2);
    }

    [Fact]
    public async Task Heartbeat_DeliveredInBurst_DoesNotThrow_UnderRealThrottle()
    {
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(
            authenticate: true,
            useRealThrottle: true);
        await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);
        await connection.StartAsync();

        // Heartbeats sent on schedule but queued behind a server/network stall execute back to back.
        PresenceHeartbeatAck[] acks = await Task.WhenAll(
            Enumerable.Range(0, 3).Select(_ => connection.InvokeAsync<PresenceHeartbeatAck>(
                "Heartbeat",
                new PresenceHeartbeatRequest { IsActive = true })));

        Assert.All(acks, ack =>
        {
            Assert.False(string.IsNullOrWhiteSpace(ack.UserKey));
            Assert.Equal("Online", ack.Status);
            Assert.Equal(1, ack.ActiveSessionCount);
            Assert.False(ack.Changed);
        });
    }

    [Fact]
    public async Task SetActivity_Duplicate_DoesNotThrow_UnderRealThrottle()
    {
        Guid contentId = Guid.Parse("15f00000-0000-0000-0000-000000000002");
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(
            authenticate: true,
            useRealThrottle: true);
        await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);
        await connection.StartAsync();

        await connection.InvokeAsync<SetResourceAck>(
            "SetCurrentResource",
            new SetResourceRequest
            {
                ResourceType = "content",
                ResourceId = contentId.ToString("D"),
            });

        SetActivityAck first = await connection.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest { Activity = "Editing" });
        Assert.True(first.Accepted);
        Assert.True(first.Changed);

        // Identical activity inside the 100ms window must soft-ack, not HubException.
        SetActivityAck duplicateBurst = await connection.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest { Activity = "Editing" });
        Assert.True(duplicateBurst.Accepted);
        Assert.False(duplicateBurst.Changed);

        SetActivityAck stillDuplicate = await connection.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest { Activity = "Editing" });
        Assert.True(stillDuplicate.Accepted);
        Assert.False(stillDuplicate.Changed);
    }

    [Fact]
    public async Task SetActivity_ChangingActivity_StillRateLimited()
    {
        Guid contentId = Guid.Parse("15f00000-0000-0000-0000-000000000003");
        await using CollaborationHubTestHost host = await CollaborationHubTestHost.StartAsync(
            authenticate: true,
            useRealThrottle: true);
        await using HubConnection connection = host.CreateClientConnection(includeAccessToken: true);
        await connection.StartAsync();

        await connection.InvokeAsync<SetResourceAck>(
            "SetCurrentResource",
            new SetResourceRequest
            {
                ResourceType = "content",
                ResourceId = contentId.ToString("D"),
            });

        Assert.True((await connection.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest { Activity = "Editing" })).Accepted);

        HubException ex = await Assert.ThrowsAsync<HubException>(() =>
            connection.InvokeAsync<SetActivityAck>(
                "SetActivity",
                new SetActivityRequest { Activity = "UnsavedChanges" }));
        Assert.Contains("rate exceeded", ex.Message, StringComparison.OrdinalIgnoreCase);

        await Task.Delay(120);
        SetActivityAck afterWindow = await connection.InvokeAsync<SetActivityAck>(
            "SetActivity",
            new SetActivityRequest { Activity = "UnsavedChanges" });
        Assert.True(afterWindow.Accepted);
        Assert.True(afterWindow.Changed);
    }

    private sealed class CollaborationHubTestHost : IAsyncDisposable
    {
        private readonly IHost _host;
        private readonly TestServer _server;

        private CollaborationHubTestHost(IHost host, TestServer server)
        {
            _host = host;
            _server = server;
            Services = host.Services;
        }

        public IServiceProvider Services { get; }

        public static async Task<CollaborationHubTestHost> StartAsync(
            bool authenticate,
            bool useRealThrottle = false)
        {
            IHostBuilder builder = new HostBuilder()
                .ConfigureWebHost(webBuilder =>
                {
                    webBuilder.UseTestServer();
                    webBuilder.ConfigureServices(services =>
                    {
                        services.AddLogging();
                        services.AddRouting();
                        services.AddSingleton(TimeProvider.System);
                        services.AddSingleton<IOptions<PresenceOptions>>(Options.Create(new PresenceOptions()));
                        services.AddSingleton<IOptions<CollaborationPrivacyOptions>>(Options.Create(new CollaborationPrivacyOptions()));
                        services.AddSingleton<IPresenceStore, InMemoryPresenceStore>();
                        services.AddSingleton<IPresenceService, PresenceService>();
                        services.AddSingleton<ICollaborationResourceResolver, CollaborationResourceResolver>();
                        services.AddSingleton<ICollaborationResourceAuthorizationService, AllowAllResourceAuthorization>();
                        services.AddSingleton<IResourcePresenceService, ResourcePresenceService>();
                        services.AddSingleton<IEditingAwarenessService, EditingAwarenessService>();
                        services.AddSingleton<ICollaborationResourceRevisionResolver, FixedRevisionResolver>();
                        services.AddSingleton<IConflictDetectionService, ConflictDetectionService>();
                        if (useRealThrottle)
                        {
                            services.AddSingleton<ICollaborationHubThrottle, CollaborationHubThrottle>();
                        }
                        else
                        {
                            services.AddSingleton<ICollaborationHubThrottle, NullCollaborationHubThrottle>();
                        }
                        services.AddSingleton<IPresenceChangePublisher, SignalRPresenceChangePublisher>();
                        services.AddSingleton<IResourcePresenceChangePublisher, SignalRResourcePresenceChangePublisher>();
                        services.AddSingleton<IEditingAwarenessChangePublisher, SignalREditingAwarenessChangePublisher>();
                        services.AddSingleton<IConflictChangePublisher, SignalRConflictChangePublisher>();
                        services.AddSingleton<ICollaborationRealtimeTransport, SignalRCollaborationRealtimeTransport>();
                        services.AddAuthentication(options =>
                            {
                                options.DefaultAuthenticateScheme = "Test";
                                options.DefaultChallengeScheme = "Test";
                            })
                            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => { });

                        services.AddAuthorization(options =>
                        {
                            options.AddPolicy("BackOfficeAccess", policy =>
                            {
                                policy.RequireAuthenticatedUser();
                            });
                        });

                        services.AddSignalR();
                        services.AddSingleton(new TestAuthOptions { Authenticate = authenticate });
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
            TestServer server = host.GetTestServer();
            return new CollaborationHubTestHost(host, server);
        }

        public HubConnection CreateClientConnection(bool includeAccessToken)
        {
            return new HubConnectionBuilder()
                .WithUrl(new Uri(_server.BaseAddress!, CollaborationConstants.HubPath.TrimStart('/')), options =>
                {
                    options.HttpMessageHandlerFactory = _ => _server.CreateHandler();
                    if (includeAccessToken)
                    {
                        options.AccessTokenProvider = () => Task.FromResult<string?>("test-token");
                    }
                })
                .Build();
        }

        public async ValueTask DisposeAsync()
        {
            await _host.StopAsync();
            _host.Dispose();
        }
    }

    private sealed class TestAuthOptions
    {
        public bool Authenticate { get; init; }
    }

    private sealed class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        private readonly TestAuthOptions _options;

        public TestAuthHandler(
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
                return Task.FromResult(AuthenticateResult.Fail("anonymous"));
            }

            ClaimsIdentity identity = new(
                [
                    new Claim("sub", AuthenticatedUserKey.ToString("D")),
                    new Claim(ClaimTypes.GivenName, "Editor"),
                ],
                authenticationType: "Test");

            ClaimsPrincipal principal = new(identity);
            AuthenticationTicket ticket = new(principal, "Test");
            return Task.FromResult(AuthenticateResult.Success(ticket));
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
            Task.FromResult(ResourceRevision.TryCreate("125"));
    }
}
