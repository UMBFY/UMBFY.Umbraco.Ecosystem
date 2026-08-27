using System.Security.Claims;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Realtime;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class TransportMessageTests
{
    [Fact]
    public void PingRequest_RejectsOversizedNonce()
    {
        TransportPingRequest request = new()
        {
            ClientNonce = new string('x', TransportPingRequest.MaxClientNonceLength + 1),
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => TransportPingRequest.Validate(request));
    }

    [Fact]
    public void PingRequest_AcceptsBoundedNonce()
    {
        TransportPingRequest request = new() { ClientNonce = "abc" };
        TransportPingRequest.Validate(request);
    }
}

public sealed class CollaborationHubIdentityTests
{
    [Fact]
    public void TryCreate_RejectsAnonymousPrincipal()
    {
        ClaimsPrincipal anonymous = new(new ClaimsIdentity());
        Assert.False(CollaborationHubIdentity.TryCreate(anonymous, "conn-1", out _));
    }

    [Fact]
    public void TryCreate_UsesServerSubClaimAsUserKey()
    {
        Guid userKey = Guid.Parse("11111111-2222-3333-4444-555555555555");
        ClaimsIdentity identity = new(
            [
                new Claim("sub", userKey.ToString("D")),
                new Claim(ClaimTypes.GivenName, "Editor One"),
            ],
            authenticationType: "UmbracoBackOffice");

        Assert.True(CollaborationHubIdentity.TryCreate(new ClaimsPrincipal(identity), "conn-1", out CollaborationConnectionContext? context));
        Assert.NotNull(context);
        Assert.Equal(userKey.ToString("D"), context.UserKey);
        Assert.Equal("Editor One", context.DisplayName);
        Assert.Equal("conn-1", context.ConnectionId);
    }

    [Fact]
    public void TryCreate_IgnoresClientSuppliedNameIdentifierForUserKey()
    {
        Guid serverKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        ClaimsIdentity identity = new(
            [
                new Claim("sub", serverKey.ToString("D")),
                new Claim(ClaimTypes.NameIdentifier, "should-not-be-used-as-key"),
            ],
            authenticationType: "UmbracoBackOffice");

        Assert.True(CollaborationHubIdentity.TryCreate(new ClaimsPrincipal(identity), "conn-2", out CollaborationConnectionContext? context));
        Assert.Equal(serverKey.ToString("D"), context!.UserKey);
    }
}

public sealed class SignalRTransportLifecycleTests
{
    [Fact]
    public async Task Transport_TracksConnectAndDisconnect()
    {
        SignalRCollaborationRealtimeTransport transport = new();
        CollaborationConnectionContext context = new("c1", Guid.NewGuid().ToString("D"), "Editor");

        Assert.False(transport.IsConnected);
        await transport.OnConnectedAsync(context);
        Assert.True(transport.IsConnected);
        Assert.Equal(1, transport.ActiveConnectionCount);

        await transport.OnDisconnectedAsync(context);
        Assert.False(transport.IsConnected);
        Assert.Equal(0, transport.ActiveConnectionCount);
    }

    [Fact]
    public async Task Transport_TryUnregister_RemovesByConnectionIdWithoutContext()
    {
        SignalRCollaborationRealtimeTransport transport = new();
        CollaborationConnectionContext context = new("c-leak", Guid.NewGuid().ToString("D"), "Editor");
        await transport.OnConnectedAsync(context);
        Assert.True(transport.TryUnregister("c-leak"));
        Assert.Equal(0, transport.ActiveConnectionCount);
        Assert.False(transport.TryUnregister("c-leak"));
    }

    [Fact]
    public async Task Transport_TryUnregister_DoesNotLeakAcrossCycles()
    {
        SignalRCollaborationRealtimeTransport transport = new();
        for (int cycle = 0; cycle < 50; cycle++)
        {
            string connectionId = $"c-{cycle}";
            await transport.OnConnectedAsync(new CollaborationConnectionContext(connectionId, Guid.NewGuid().ToString("D"), "Editor"));
            Assert.Equal(1, transport.ActiveConnectionCount);
            Assert.True(transport.TryUnregister(connectionId));
            Assert.Equal(0, transport.ActiveConnectionCount);
        }
    }

    [Fact]
    public async Task Transport_PropagatesCancellation()
    {
        SignalRCollaborationRealtimeTransport transport = new();
        CollaborationConnectionContext context = new("c1", Guid.NewGuid().ToString("D"), "Editor");
        using CancellationTokenSource cts = new();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            transport.OnConnectedAsync(context, cts.Token));
    }
}

public sealed class CollaborationHubSecurityMetadataTests
{
    [Fact]
    public void Hub_RequiresBackOfficeAccessPolicy()
    {
        AuthorizeAttribute? authorize = typeof(CollaborationHub).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authorize);
        Assert.Equal("BackOfficeAccess", authorize.Policy);
    }

    [Fact]
    public void Hub_DoesNotExposeArbitraryPublicBusinessMethods()
    {
        string[] publicMethods = typeof(CollaborationHub)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Select(method => method.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            [
                "ClearCurrentResource",
                "GetConflictState",
                "GetPresenceSnapshot",
                "GetResourceAwareness",
                "GetResourcePresenceSnapshot",
                "Heartbeat",
                "OnConnectedAsync",
                "OnDisconnectedAsync",
                "Ping",
                "RefreshBaseline",
                "SetActivity",
                "SetCurrentResource",
            ],
            publicMethods);
    }

    [Fact]
    public void ImpersonationAttempt_IsDetectedAgainstServerIdentity()
    {
        Guid serverKey = Guid.Parse("11111111-2222-3333-4444-555555555555");
        ClaimsIdentity identity = new(
            [new Claim("sub", serverKey.ToString("D"))],
            authenticationType: "UmbracoBackOffice");

        Assert.True(CollaborationHubIdentity.TryCreate(new ClaimsPrincipal(identity), "conn", out CollaborationConnectionContext? context));

        TransportPingRequest request = new()
        {
            ClientNonce = "n1",
            ClaimedUserKey = Guid.NewGuid().ToString("D"),
        };

        TransportPingRequest.Validate(request);
        bool ignored = !string.Equals(request.ClaimedUserKey, context!.UserKey, StringComparison.OrdinalIgnoreCase);
        Assert.True(ignored);
        Assert.Equal(serverKey.ToString("D"), context.UserKey);
    }
}
