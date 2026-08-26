using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// Authenticated Collaboration SignalR hub. Identity is always server-derived.
/// </summary>
[Authorize(Policy = "BackOfficeAccess")]
public sealed class CollaborationHub : Hub
{
    private readonly ICollaborationRealtimeTransport _transport;
    private readonly IPresenceService _presenceService;
    private readonly IResourcePresenceService _resourcePresenceService;
    private readonly IEditingAwarenessService _editingAwarenessService;
    private readonly IConflictDetectionService _conflictDetectionService;
    private readonly IPresenceChangePublisher _presencePublisher;
    private readonly IResourcePresenceChangePublisher _resourcePublisher;
    private readonly IEditingAwarenessChangePublisher _editingPublisher;
    private readonly IConflictChangePublisher _conflictPublisher;
    private readonly ICollaborationResourceResolver _resourceResolver;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CollaborationHub> _logger;

    public CollaborationHub(
        ICollaborationRealtimeTransport transport,
        IPresenceService presenceService,
        IResourcePresenceService resourcePresenceService,
        IEditingAwarenessService editingAwarenessService,
        IConflictDetectionService conflictDetectionService,
        IPresenceChangePublisher presencePublisher,
        IResourcePresenceChangePublisher resourcePublisher,
        IEditingAwarenessChangePublisher editingPublisher,
        IConflictChangePublisher conflictPublisher,
        ICollaborationResourceResolver resourceResolver,
        ILogger<CollaborationHub> logger,
        TimeProvider? timeProvider = null)
    {
        _transport = transport;
        _presenceService = presenceService;
        _resourcePresenceService = resourcePresenceService;
        _editingAwarenessService = editingAwarenessService;
        _conflictDetectionService = conflictDetectionService;
        _presencePublisher = presencePublisher;
        _resourcePublisher = resourcePublisher;
        _editingPublisher = editingPublisher;
        _conflictPublisher = conflictPublisher;
        _resourceResolver = resourceResolver;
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

            IReadOnlyList<ResourceActivityChange> activityLeave =
                _editingAwarenessService.PreviewLeaveChanges(context.ConnectionId);
            foreach (ResourceActivityChange change in activityLeave)
            {
                await _editingPublisher.PublishChangeAsync(change, CancellationToken.None).ConfigureAwait(false);
            }

            await _conflictDetectionService
                .ClearSessionConflictAsync(context.ConnectionId, CancellationToken.None)
                .ConfigureAwait(false);

            ResourcePresenceMutationResult resourceClear = await _resourcePresenceService
                .ClearSessionResourceAsync(context.ConnectionId, CancellationToken.None)
                .ConfigureAwait(false);
            foreach (ResourcePresenceChange change in resourceClear.Changes)
            {
                await _resourcePublisher.PublishChangeAsync(change, CancellationToken.None).ConfigureAwait(false);
            }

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

    public async Task<SetResourceAck> SetCurrentResource(SetResourceRequest? request)
    {
        request ??= new SetResourceRequest();
        SetResourceRequest.Validate(request);

        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            || context is null)
        {
            throw new HubException("Authenticated backoffice identity is required.");
        }

        bool ignoredClaim = !string.IsNullOrWhiteSpace(request.ClaimedUserKey)
            && !string.Equals(request.ClaimedUserKey.Trim(), context.UserKey, StringComparison.OrdinalIgnoreCase);

        ResourceResolutionResult resolution = _resourceResolver.ResolveClaim(request.ToClaim());
        string? nextResourceKey = resolution.Success ? resolution.Resource?.ResourceKey : null;

        IReadOnlyList<ResourceActivityChange> activityLeave = nextResourceKey is null
            ? Array.Empty<ResourceActivityChange>()
            : _editingAwarenessService.PreviewResourceTransition(context.ConnectionId, nextResourceKey);

        ResourcePresenceMutationResult result = await _resourcePresenceService
            .SetSessionResourceAsync(context.ConnectionId, request.ToClaim(), Context.ConnectionAborted)
            .ConfigureAwait(false);

        if (!result.SessionFound)
        {
            await _presenceService.RegisterSessionAsync(context, Context.ConnectionAborted).ConfigureAwait(false);
            activityLeave = nextResourceKey is null
                ? Array.Empty<ResourceActivityChange>()
                : _editingAwarenessService.PreviewResourceTransition(context.ConnectionId, nextResourceKey);
            result = await _resourcePresenceService
                .SetSessionResourceAsync(context.ConnectionId, request.ToClaim(), Context.ConnectionAborted)
                .ConfigureAwait(false);
        }

        if (result.Accepted)
        {
            foreach (ResourceActivityChange change in activityLeave)
            {
                await _editingPublisher.PublishChangeAsync(change, Context.ConnectionAborted).ConfigureAwait(false);
            }
        }

        foreach (ResourcePresenceChange change in result.Changes)
        {
            await _resourcePublisher.PublishChangeAsync(change, Context.ConnectionAborted).ConfigureAwait(false);
        }

        ConflictStateDto? conflictDto = null;
        if (result.Accepted && result.Snapshot is not null)
        {
            await _resourcePublisher
                .PublishSnapshotAsync(context.ConnectionId, result.Snapshot, Context.ConnectionAborted)
                .ConfigureAwait(false);

            ResourceAwarenessSnapshot awareness = await _editingAwarenessService
                .GetResourceAwarenessAsync(result.Snapshot.Resource.ResourceKey, Context.ConnectionAborted)
                .ConfigureAwait(false);
            await _editingPublisher
                .PublishSnapshotAsync(context.ConnectionId, awareness, Context.ConnectionAborted)
                .ConfigureAwait(false);

            ConflictMutationResult conflict = await _conflictDetectionService
                .CaptureBaselineAsync(context.ConnectionId, Context.ConnectionAborted)
                .ConfigureAwait(false);
            if (conflict.State is not null)
            {
                conflictDto = ConflictStateDto.From(conflict.State);
                await _conflictPublisher
                    .PublishToConnectionAsync(context.ConnectionId, conflict.State, Context.ConnectionAborted)
                    .ConfigureAwait(false);
            }
        }

        return new SetResourceAck
        {
            Accepted = result.Accepted,
            Error = result.Error,
            Changed = result.Changes.Count > 0,
            IgnoredClaimedUserKey = ignoredClaim,
            Snapshot = result.Snapshot is null ? null : ResourcePresenceSnapshotDto.From(result.Snapshot),
            Conflict = conflictDto,
        };
    }

    public async Task<SetResourceAck> ClearCurrentResource()
    {
        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            || context is null)
        {
            throw new HubException("Authenticated backoffice identity is required.");
        }

        IReadOnlyList<ResourceActivityChange> activityLeave =
            _editingAwarenessService.PreviewLeaveChanges(context.ConnectionId);

        await _conflictDetectionService
            .ClearSessionConflictAsync(context.ConnectionId, Context.ConnectionAborted)
            .ConfigureAwait(false);

        ResourcePresenceMutationResult result = await _resourcePresenceService
            .ClearSessionResourceAsync(context.ConnectionId, Context.ConnectionAborted)
            .ConfigureAwait(false);

        foreach (ResourceActivityChange change in activityLeave)
        {
            await _editingPublisher.PublishChangeAsync(change, Context.ConnectionAborted).ConfigureAwait(false);
        }

        foreach (ResourcePresenceChange change in result.Changes)
        {
            await _resourcePublisher.PublishChangeAsync(change, Context.ConnectionAborted).ConfigureAwait(false);
        }

        return new SetResourceAck
        {
            Accepted = result.Accepted || result.SessionFound,
            Changed = result.Changes.Count > 0,
        };
    }

    public async Task<ResourcePresenceSnapshotDto> GetResourcePresenceSnapshot(string resourceKey)
    {
        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? _)
            || string.IsNullOrWhiteSpace(resourceKey))
        {
            throw new HubException("Authenticated backoffice identity and resource key are required.");
        }

        if (!_resourceResolver.TryResolve(resourceKey, out CollaborationResource _))
        {
            throw new HubException("Invalid resource key.");
        }

        ResourcePresenceSnapshot snapshot = await _resourcePresenceService
            .GetResourcePresenceSnapshotAsync(resourceKey.Trim(), Context.ConnectionAborted)
            .ConfigureAwait(false);

        return ResourcePresenceSnapshotDto.From(snapshot);
    }

    public async Task<SetActivityAck> SetActivity(SetActivityRequest? request)
    {
        request ??= new SetActivityRequest();
        SetActivityRequest.Validate(request);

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
                "Ignoring client-claimed user key on Collaboration SetActivity for connection {ConnectionId}.",
                Context.ConnectionId);
        }

        if (!request.TryParseActivity(out ResourceActivity activity))
        {
            return new SetActivityAck
            {
                Accepted = false,
                Error = "Invalid activity.",
                IgnoredClaimedUserKey = ignoredClaim,
            };
        }

        EditingAwarenessMutationResult result = await _editingAwarenessService
            .SetActivityAsync(context.ConnectionId, activity, Context.ConnectionAborted)
            .ConfigureAwait(false);

        if (!result.SessionFound)
        {
            await _presenceService.RegisterSessionAsync(context, Context.ConnectionAborted).ConfigureAwait(false);
            result = await _editingAwarenessService
                .SetActivityAsync(context.ConnectionId, activity, Context.ConnectionAborted)
                .ConfigureAwait(false);
        }

        if (result.Change is not null)
        {
            await _editingPublisher.PublishChangeAsync(result.Change, Context.ConnectionAborted).ConfigureAwait(false);
        }

        if (result.Snapshot is not null)
        {
            await _editingPublisher
                .PublishSnapshotAsync(context.ConnectionId, result.Snapshot, Context.ConnectionAborted)
                .ConfigureAwait(false);
        }

        ConflictStateDto? conflictDto = null;
        if (result.Accepted)
        {
            ConflictMutationResult conflict = await _conflictDetectionService
                .RecalculateForSessionAsync(context.ConnectionId, Context.ConnectionAborted)
                .ConfigureAwait(false);
            if (conflict.Change is not null)
            {
                await _conflictPublisher
                    .PublishToConnectionAsync(context.ConnectionId, conflict.Change.State, Context.ConnectionAborted)
                    .ConfigureAwait(false);
            }

            if (conflict.State is not null)
            {
                conflictDto = ConflictStateDto.From(conflict.State);
            }
        }

        return new SetActivityAck
        {
            Accepted = result.Accepted,
            Error = result.Error,
            Changed = result.Change is not null,
            IgnoredClaimedUserKey = ignoredClaim,
            Snapshot = result.Snapshot is null ? null : ResourceAwarenessSnapshotDto.From(result.Snapshot),
            Conflict = conflictDto,
        };
    }

    public async Task<ResourceAwarenessSnapshotDto> GetResourceAwareness(string resourceKey)
    {
        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? _)
            || string.IsNullOrWhiteSpace(resourceKey))
        {
            throw new HubException("Authenticated backoffice identity and resource key are required.");
        }

        if (!_resourceResolver.TryResolve(resourceKey, out CollaborationResource _))
        {
            throw new HubException("Invalid resource key.");
        }

        ResourceAwarenessSnapshot snapshot = await _editingAwarenessService
            .GetResourceAwarenessAsync(resourceKey.Trim(), Context.ConnectionAborted)
            .ConfigureAwait(false);

        return ResourceAwarenessSnapshotDto.From(snapshot);
    }

    public async Task<ConflictStateAck> GetConflictState()
    {
        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            || context is null)
        {
            throw new HubException("Authenticated backoffice identity is required.");
        }

        SessionConflictState? state = await _conflictDetectionService
            .GetConflictStateAsync(context.ConnectionId, Context.ConnectionAborted)
            .ConfigureAwait(false);

        return new ConflictStateAck
        {
            Accepted = state is not null,
            State = state is null ? null : ConflictStateDto.From(state),
        };
    }

    /// <summary>
    /// Explicit safe refresh / own-save confirmation for this session only.
    /// Server re-resolves latest revision; client cannot supply a revision token.
    /// </summary>
    public async Task<ConflictStateAck> RefreshBaseline()
    {
        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            || context is null)
        {
            throw new HubException("Authenticated backoffice identity is required.");
        }

        ConflictMutationResult result = await _conflictDetectionService
            .RefreshBaselineAsync(context.ConnectionId, Context.ConnectionAborted)
            .ConfigureAwait(false);

        if (result.State is not null)
        {
            await _conflictPublisher
                .PublishToConnectionAsync(context.ConnectionId, result.State, Context.ConnectionAborted)
                .ConfigureAwait(false);
        }

        return new ConflictStateAck
        {
            Accepted = result.Accepted,
            Error = result.Error,
            State = result.State is null ? null : ConflictStateDto.From(result.State),
        };
    }
}
