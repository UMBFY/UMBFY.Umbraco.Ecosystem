using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;

namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// Authenticated Collaboration SignalR hub. Identity is always server-derived.
/// </summary>
[Authorize(Policy = "BackOfficeAccess")]
public sealed class CollaborationHub : Hub
{
    private readonly ICollaborationRealtimeTransport _transport;
    private readonly ILogger<CollaborationHub> _logger;

    public CollaborationHub(ICollaborationRealtimeTransport transport, ILogger<CollaborationHub> logger)
    {
        _transport = transport;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            || context is null)
        {
            _logger.LogWarning("Rejecting Collaboration hub connection without authenticated backoffice identity.");
            Context.Abort();
            return;
        }

        await _transport.OnConnectedAsync(context, Context.ConnectionAborted).ConfigureAwait(false);
        await base.OnConnectedAsync().ConfigureAwait(false);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            && context is not null)
        {
            await _transport.OnDisconnectedAsync(context, CancellationToken.None).ConfigureAwait(false);
        }

        await base.OnDisconnectedAsync(exception).ConfigureAwait(false);
    }

    /// <summary>
    /// Transport health ping. Client-claimed identity is never authoritative.
    /// </summary>
    public Task<TransportPingAck> Ping(TransportPingRequest? request)
    {
        request ??= new TransportPingRequest();
        TransportPingRequest.Validate(request);

        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            || context is null)
        {
            throw new HubException("Authenticated backoffice identity is required.");
        }

        bool ignoredClaim = !string.IsNullOrWhiteSpace(request.ClaimedUserKey)
            && !string.Equals(request.ClaimedUserKey.Trim(), context.UserKey, StringComparison.OrdinalIgnoreCase);

        if (ignoredClaim)
        {
            _logger.LogWarning(
                "Ignoring client-claimed user key on Collaboration ping for connection {ConnectionId}.",
                Context.ConnectionId);
        }

        return Task.FromResult(new TransportPingAck
        {
            ConnectionId = context.ConnectionId,
            UserKey = context.UserKey,
            ServerUtc = DateTimeOffset.UtcNow,
            ClientNonce = request.ClientNonce,
            IgnoredClaimedUserKey = ignoredClaim,
        });
    }
}
