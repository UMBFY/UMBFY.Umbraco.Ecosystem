using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// Authenticated Collaboration SignalR hub. Identity is always server-derived.
/// </summary>
[Authorize(Policy = "BackOfficeAccess")]
public sealed class CollaborationHub : Microsoft.AspNetCore.SignalR.Hub
{
    private static readonly TimeSpan HeartbeatMinInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ResourceMinInterval = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan ActivityMinInterval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan SnapshotMinInterval = TimeSpan.FromMilliseconds(100);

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
    private readonly ICollaborationResourceAuthorizationService _resourceAuthorization;
    private readonly ICollaborationHubThrottle _throttle;
    private readonly CollaborationPrivacyOptions _privacy;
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
        ICollaborationResourceAuthorizationService resourceAuthorization,
        ICollaborationHubThrottle throttle,
        IOptions<CollaborationPrivacyOptions> privacy,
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
        _resourceAuthorization = resourceAuthorization ?? throw new ArgumentNullException(nameof(resourceAuthorization));
        _throttle = throttle ?? throw new ArgumentNullException(nameof(throttle));
        ArgumentNullException.ThrowIfNull(privacy);
        _privacy = privacy.Value;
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
        // Always unregister by connection id. On client StopAsync / network drop, Context.User may
        // no longer resolve through CollaborationHubIdentity.TryCreate, which previously leaked
        // ActiveConnectionCount and session cleanup.
        string connectionId = Context.ConnectionId;
        if (!_transport.TryUnregister(connectionId)
            && CollaborationHubIdentity.TryCreate(Context.User, connectionId, out CollaborationConnectionContext? context)
            && context is not null)
        {
            await _transport.OnDisconnectedAsync(context, CancellationToken.None).ConfigureAwait(false);
        }

        IReadOnlyList<ResourceActivityChange> activityLeave =
            _editingAwarenessService.PreviewLeaveChanges(connectionId);
        foreach (ResourceActivityChange change in activityLeave)
        {
            await _editingPublisher.PublishChangeAsync(change, CancellationToken.None).ConfigureAwait(false);
        }

        await _conflictDetectionService
            .ClearSessionConflictAsync(connectionId, CancellationToken.None)
            .ConfigureAwait(false);

        ResourcePresenceMutationResult resourceClear = await _resourcePresenceService
            .ClearSessionResourceAsync(connectionId, CancellationToken.None)
            .ConfigureAwait(false);
        foreach (ResourcePresenceChange change in resourceClear.Changes)
        {
            await _resourcePublisher.PublishChangeAsync(change, CancellationToken.None).ConfigureAwait(false);
        }

        PresenceMutationResult disconnect = await _presenceService
            .DisconnectSessionAsync(connectionId, CancellationToken.None)
            .ConfigureAwait(false);

        if (disconnect.Change is not null)
        {
            await _presencePublisher
                .PublishChangeAsync(disconnect.Change, CancellationToken.None)
                .ConfigureAwait(false);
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

        // Heartbeats sent on schedule can queue behind a stall and then execute back to back. They are
        // idempotent, so acknowledge the surplus without touching the session instead of throwing.
        if (!_throttle.TryAllow(Context.ConnectionId, "Heartbeat", HeartbeatMinInterval))
        {
            _logger.LogDebug(
                "Collaboration heartbeat coalesced for connection {ConnectionId}.",
                Context.ConnectionId);
            UserPresence? presence = await _presenceService
                .GetUserPresenceAsync(context.UserKey, Context.ConnectionAborted)
                .ConfigureAwait(false);
            return new PresenceHeartbeatAck
            {
                UserKey = context.UserKey,
                Status = presence?.Status.ToString() ?? UserPresenceState.Offline.ToString(),
                ActiveSessionCount = presence?.ActiveSessionCount ?? 0,
                ServerUtc = _timeProvider.GetUtcNow(),
                IgnoredClaimedUserKey = ignoredClaim,
                Changed = false,
            };
        }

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
            result = await _presenceService.RegisterSessionAsync(context, Context.ConnectionAborted).ConfigureAwait(false);
            if (request.IsActive == false)
            {
                result = await _presenceService
                    .HeartbeatAsync(context.ConnectionId, isActive: false, Context.ConnectionAborted)
                    .ConfigureAwait(false);
            }
        }

        if (result.Change is not null)
        {
            await _presencePublisher.PublishChangeAsync(result.Change, Context.ConnectionAborted).ConfigureAwait(false);
        }

        return new PresenceHeartbeatAck
        {
            UserKey = context.UserKey,
            Status = result.Presence?.Status.ToString() ?? UserPresenceState.Offline.ToString(),
            ActiveSessionCount = result.Presence?.ActiveSessionCount ?? 0,
            ServerUtc = _timeProvider.GetUtcNow(),
            IgnoredClaimedUserKey = ignoredClaim,
            Changed = result.Change is not null,
        };
    }

    public async Task<PresenceSnapshotDto> GetPresenceSnapshot()
    {
        EnsureThrottle("GetPresenceSnapshot", SnapshotMinInterval);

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
            SelfUserKey = context.UserKey,
            ServerUtc = _timeProvider.GetUtcNow(),
        };
    }

    public async Task<SetResourceAck> SetCurrentResource(SetResourceRequest? request)
    {
        request ??= new SetResourceRequest();
        SetResourceRequest.Validate(request);
        EnsureThrottle("SetCurrentResource", ResourceMinInterval);

        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            || context is null)
        {
            throw new HubException("Authenticated backoffice identity is required.");
        }

        bool ignoredClaim = !string.IsNullOrWhiteSpace(request.ClaimedUserKey)
            && !string.Equals(request.ClaimedUserKey.Trim(), context.UserKey, StringComparison.OrdinalIgnoreCase);

        ResourceResolutionResult resolution = _resourceResolver.ResolveClaim(request.ToClaim());
        if (!resolution.Success || resolution.Resource is null)
        {
            return new SetResourceAck
            {
                Accepted = false,
                Error = resolution.Error ?? "Invalid resource.",
                IgnoredClaimedUserKey = ignoredClaim,
            };
        }

        if (!await _resourceAuthorization
                .CanAccessAsync(context.UserKey, resolution.Resource.Resource, Context.ConnectionAborted)
                .ConfigureAwait(false))
        {
            // Expected browse-denial of inaccessible content — keep soft deny, avoid warning spam.
            _logger.LogDebug(
                "Denied Collaboration resource enter for unauthorized {ResourceType}.",
                resolution.Resource.Resource.Type);
            return new SetResourceAck
            {
                Accepted = false,
                Error = "Resource access denied.",
                IgnoredClaimedUserKey = ignoredClaim,
            };
        }

        ResolvedResourcePresence authorizedResource = ApplyPrivacy(resolution.Resource);
        string nextResourceKey = authorizedResource.ResourceKey;

        IReadOnlyList<ResourceActivityChange> activityLeave =
            _editingAwarenessService.PreviewResourceTransition(context.ConnectionId, nextResourceKey);

        ResourcePresenceMutationResult result = await _resourcePresenceService
            .SetSessionResourceAsync(context.ConnectionId, request.ToClaim(), Context.ConnectionAborted)
            .ConfigureAwait(false);

        if (!result.SessionFound)
        {
            await _presenceService.RegisterSessionAsync(context, Context.ConnectionAborted).ConfigureAwait(false);
            activityLeave = _editingAwarenessService.PreviewResourceTransition(context.ConnectionId, nextResourceKey);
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

            if (_privacy.ShowEditingState)
            {
                ResourceAwarenessSnapshot awareness = await _editingAwarenessService
                    .GetResourceAwarenessAsync(result.Snapshot.Resource.ResourceKey, Context.ConnectionAborted)
                    .ConfigureAwait(false);
                await _editingPublisher
                    .PublishSnapshotAsync(context.ConnectionId, awareness, Context.ConnectionAborted)
                    .ConfigureAwait(false);
            }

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
            Snapshot = result.Snapshot is null ? null : ResourcePresenceSnapshotDto.From(result.Snapshot, _privacy),
            Conflict = conflictDto,
        };
    }

    public async Task<SetResourceAck> ClearCurrentResource()
    {
        EnsureThrottle("ClearCurrentResource", ResourceMinInterval);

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
        EnsureThrottle("GetResourcePresenceSnapshot", SnapshotMinInterval);

        CollaborationResource resource = await RequireAuthorizedResourceAsync(resourceKey).ConfigureAwait(false);

        ResourcePresenceSnapshot snapshot = await _resourcePresenceService
            .GetResourcePresenceSnapshotAsync(resource.Key, Context.ConnectionAborted)
            .ConfigureAwait(false);

        return ResourcePresenceSnapshotDto.From(snapshot, _privacy);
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

        if (!_privacy.ShowEditingState)
        {
            return new SetActivityAck
            {
                Accepted = false,
                Error = "Editing awareness is disabled.",
                IgnoredClaimedUserKey = ignoredClaim,
            };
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

        // Benign identical activity: soft-ack without advancing/enforcing the rate window.
        // Domain already treats duplicates as no-ops; throttle must not throw HubException for them.
        ResourceActivity? currentActivity = _editingAwarenessService.TryGetSessionActivity(context.ConnectionId);
        if (currentActivity == activity)
        {
            _logger.LogDebug(
                "Collaboration SetActivity coalesced duplicate {Activity} for connection {ConnectionId}.",
                activity,
                Context.ConnectionId);
            return new SetActivityAck
            {
                Accepted = true,
                Changed = false,
                IgnoredClaimedUserKey = ignoredClaim,
            };
        }

        EnsureThrottle("SetActivity", ActivityMinInterval);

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
            Snapshot = result.Snapshot is null ? null : ResourceAwarenessSnapshotDto.From(result.Snapshot, _privacy),
            Conflict = conflictDto,
        };
    }

    public async Task<ResourceAwarenessSnapshotDto> GetResourceAwareness(string resourceKey)
    {
        EnsureThrottle("GetResourceAwareness", SnapshotMinInterval);

        CollaborationResource resource = await RequireAuthorizedResourceAsync(resourceKey).ConfigureAwait(false);

        if (!_privacy.ShowEditingState)
        {
            return new ResourceAwarenessSnapshotDto
            {
                Resource = ResourcePresenceSnapshotDto.ToResourceDto(
                    new ResolvedResourcePresence(resource, displayName: null),
                    _privacy),
                Collaborators = [],
                ServerUtc = _timeProvider.GetUtcNow(),
            };
        }

        ResourceAwarenessSnapshot snapshot = await _editingAwarenessService
            .GetResourceAwarenessAsync(resource.Key, Context.ConnectionAborted)
            .ConfigureAwait(false);

        return ResourceAwarenessSnapshotDto.From(snapshot, _privacy);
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
    /// </summary>
    public async Task<ConflictStateAck> RefreshBaseline()
    {
        EnsureThrottle("RefreshBaseline", ResourceMinInterval);

        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            || context is null)
        {
            throw new HubException("Authenticated backoffice identity is required.");
        }

        ConflictMutationResult result = await _conflictDetectionService
            .RefreshBaselineAsync(context.ConnectionId, Context.ConnectionAborted)
            .ConfigureAwait(false);

        if (result.Change is not null)
        {
            await _conflictPublisher
                .PublishToConnectionAsync(context.ConnectionId, result.Change.State, Context.ConnectionAborted)
                .ConfigureAwait(false);
        }

        return new ConflictStateAck
        {
            Accepted = result.Accepted,
            Error = result.Error,
            State = result.State is null ? null : ConflictStateDto.From(result.State),
        };
    }

    private void EnsureThrottle(string operation, TimeSpan minInterval)
    {
        if (!_throttle.TryAllow(Context.ConnectionId, operation, minInterval))
        {
            _logger.LogWarning(
                "Collaboration hub rate limit exceeded for {Operation} on connection {ConnectionId}.",
                operation,
                Context.ConnectionId);
            throw new HubException("Collaboration request rate exceeded.");
        }
    }

    private async Task<CollaborationResource> RequireAuthorizedResourceAsync(string resourceKey)
    {
        if (!CollaborationHubIdentity.TryCreate(Context.User, Context.ConnectionId, out CollaborationConnectionContext? context)
            || context is null
            || string.IsNullOrWhiteSpace(resourceKey)
            || resourceKey.Length > CollaborationInputLimits.MaxResourceKeyLength)
        {
            throw new HubException("Authenticated backoffice identity and resource key are required.");
        }

        if (!_resourceResolver.TryResolve(resourceKey, out CollaborationResource resource))
        {
            throw new HubException("Invalid resource key.");
        }

        if (!await _resourceAuthorization
                .CanAccessAsync(context.UserKey, resource, Context.ConnectionAborted)
                .ConfigureAwait(false))
        {
            _logger.LogDebug(
                "Denied Collaboration resource snapshot for unauthorized {ResourceType}.",
                resource.Type);
            throw new HubException("Resource access denied.");
        }

        return resource;
    }

    private ResolvedResourcePresence ApplyPrivacy(ResolvedResourcePresence resource)
    {
        if (_privacy.ShowResourceNames)
        {
            return resource;
        }

        return new ResolvedResourcePresence(resource.Resource, displayName: null);
    }
}
