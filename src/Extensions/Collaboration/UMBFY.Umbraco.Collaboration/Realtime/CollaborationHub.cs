using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Presence;

namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// Authenticated Collaboration SignalR hub. Identity is always server-derived.
/// </summary>
[Authorize(Policy = "BackOfficeAccess")]
public sealed class CollaborationHub : Hub
{
    private readonly ICollaborationRealtimeTransport _transport;
    private readonly IPresenceService _presenceService;
    private readonly IPresenceChangePublisher _presencePublisher;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CollaborationHub> _logger;

    public CollaborationHub(
        ICollaborationRealtimeTransport transport,
        IPresenceService presenceService,
        IPresenceChangePublisher presencePublisher,
        ILogger<CollaborationHub> logger,
        TimeProvider? timeProvider = null)
    {
        _transport = transport;
        _presenceService = presenceService;
        _presencePublisher = presencePublisher;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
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

        PresenceMutationResult registration = await _presenceService
            .RegisterSessionAsync(context, Context.ConnectionAborted)
            .ConfigureAwait(false);

        IReadOnlyList<UserPresence> snapshot = await _presenceService
            .GetOnlineUsersAsync(Context.ConnectionAborted)
            .ConfigureAwait(false);

        await _presencePublisher
            .PublishSnapshotAsync(context.ConnectionId, snapshot, Context.ConnectionAborted)
            .ConfigureAwait(false);

        if (registration.Change is not null)
        {
            await _presencePublisher
                .PublishChangeAsync(registration.Change, Context.ConnectionAborted)
                .ConfigureAwait(false);
        }

        await base.OnConnectedAsync().ConfigureAwait(false);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            && context is not null)
        {
            await _transport.OnDisconnectedAsync(context, CancellationToken.None).ConfigureAwait(false);

            PresenceMutationResult disconnect = await _presenceService
                .DisconnectSessionAsync(context.ConnectionId, CancellationToken.None)
                .ConfigureAwait(false);

            if (disconnect.Change is not null)
            {
                await _presencePublisher
                    .PublishChangeAsync(disconnect.Change, CancellationToken.None)
                    .ConfigureAwait(false);
            }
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
            ServerUtc = _timeProvider.GetUtcNow(),
            ClientNonce = request.ClientNonce,
            IgnoredClaimedUserKey = ignoredClaim,
        });
    }

    /// <summary>
    /// Bounded presence heartbeat. Identity is server-derived; claimed keys are ignored.
    /// </summary>
    public async Task<PresenceHeartbeatAck> Heartbeat(PresenceHeartbeatRequest? request)
    {
        request ??= new PresenceHeartbeatRequest();
        PresenceHeartbeatRequest.Validate(request);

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
                "Ignoring client-claimed user key on Collaboration heartbeat for connection {ConnectionId}.",
                Context.ConnectionId);
        }

        PresenceMutationResult result = await _presenceService
            .HeartbeatAsync(context.ConnectionId, request.IsActive, Context.ConnectionAborted)
            .ConfigureAwait(false);

        if (!result.SessionFound)
        {
            // Abrupt reconnect race: re-register then heartbeat.
            await _presenceService.RegisterSessionAsync(context, Context.ConnectionAborted).ConfigureAwait(false);
            result = await _presenceService
                .HeartbeatAsync(context.ConnectionId, request.IsActive, Context.ConnectionAborted)
                .ConfigureAwait(false);
        }

        if (result.Change is not null)
        {
            await _presencePublisher.PublishChangeAsync(result.Change, Context.ConnectionAborted).ConfigureAwait(false);
        }

        UserPresence? presence = result.Presence;
        return new PresenceHeartbeatAck
        {
            UserKey = context.UserKey,
            Status = presence?.Status.ToString() ?? UserPresenceState.Offline.ToString(),
            ActiveSessionCount = presence?.ActiveSessionCount ?? 0,
            ServerUtc = _timeProvider.GetUtcNow(),
            IgnoredClaimedUserKey = ignoredClaim,
            Changed = result.Change is not null,
        };
    }

    /// <summary>
    /// Returns the current active presence snapshot for the calling connection.
    /// </summary>
    public async Task<PresenceSnapshotDto> GetPresenceSnapshot()
    {
        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            || context is null)
        {
            throw new HubException("Authenticated backoffice identity is required.");
        }

        IReadOnlyList<UserPresence> users = await _presenceService
            .GetOnlineUsersAsync(Context.ConnectionAborted)
            .ConfigureAwait(false);

        return new PresenceSnapshotDto
        {
            Users = users.Select(PresenceUserDto.From).ToArray(),
            ServerUtc = _timeProvider.GetUtcNow(),
        };
    }
}
