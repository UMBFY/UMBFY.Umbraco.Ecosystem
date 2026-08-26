using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Conflicts;

/// <summary>
/// Session-scoped conflict awareness. SignalR-free and Umbraco-neutral.
/// </summary>
public sealed class ConflictDetectionService : IConflictDetectionService
{
    private readonly IPresenceStore _store;
    private readonly ICollaborationResourceRevisionResolver _revisionResolver;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ConflictDetectionService> _logger;
    private readonly object _mutationGate = new();

    public ConflictDetectionService(
        IPresenceStore store,
        ICollaborationResourceRevisionResolver revisionResolver,
        ILogger<ConflictDetectionService> logger,
        TimeProvider? timeProvider = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _revisionResolver = revisionResolver ?? throw new ArgumentNullException(nameof(revisionResolver));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<ConflictMutationResult> CaptureBaselineAsync(
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult(ConflictMutationResult.NotFound);
        }

        lock (_mutationGate)
        {
            PresenceSession? session = Find(connectionId, cancellationToken);
            if (session is null)
            {
                return Task.FromResult(ConflictMutationResult.NotFound);
            }

            if (session.CurrentResource is null)
            {
                return Task.FromResult(ConflictMutationResult.Rejected("Current resource is required."));
            }

            // Same-resource re-entry must not silently replace an existing baseline.
            if (session.ConflictDetectionAvailable && session.BaselineRevision is not null)
            {
                return Task.FromResult(ConflictMutationResult.Ok(
                    ToState(session),
                    change: null));
            }

            ConflictState prior = session.ConflictState;
            bool priorAvailable = session.ConflictDetectionAvailable;
            ResourceRevision? revision = ResolveLatest(session.CurrentResource.Resource, cancellationToken);
            if (revision is null)
            {
                session.MarkConflictDetectionUnavailable();
                session.TouchSeen(_timeProvider.GetUtcNow());
                Upsert(session, cancellationToken);
                SessionConflictState unavailable = ToState(session);
                SessionConflictChange? change = priorAvailable || prior != ConflictState.None
                    ? new SessionConflictChange(session.ConnectionId, unavailable)
                    : new SessionConflictChange(session.ConnectionId, unavailable);
                return Task.FromResult(ConflictMutationResult.Ok(unavailable, change));
            }

            session.CaptureBaseline(revision);
            session.TouchSeen(_timeProvider.GetUtcNow());
            Upsert(session, cancellationToken);

            SessionConflictState state = ToState(session);
            return Task.FromResult(ConflictMutationResult.Ok(
                state,
                new SessionConflictChange(session.ConnectionId, state)));
        }
    }

    public Task<IReadOnlyList<SessionConflictChange>> EvaluateRemoteChangeAsync(
        CollaborationResource resource,
        ResourceRevision? knownRevision = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(resource);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_mutationGate)
        {
            // Always re-resolve latest — never treat a single event revision as final safety.
            ResourceRevision? latest = ResolveLatest(resource, cancellationToken) ?? knownRevision;
            IReadOnlyList<PresenceSession> sessions = _store
                .GetSessionsForResourceAsync(resource.Key, cancellationToken)
                .GetAwaiter()
                .GetResult();

            List<SessionConflictChange> changes = new();
            foreach (PresenceSession session in sessions)
            {
                ConflictState prior = session.ConflictState;
                bool priorAvailable = session.ConflictDetectionAvailable;
                string? priorBaseline = session.BaselineRevision?.Value;
                string? priorLatest = session.LastKnownLatestRevision?.Value;

                session.ApplyConflictEvaluation(latest);
                session.TouchSeen(_timeProvider.GetUtcNow());
                Upsert(session, cancellationToken);

                SessionConflictState state = ToState(session);
                bool meaningful = prior != state.State
                    || priorAvailable != state.DetectionAvailable
                    || !string.Equals(priorBaseline, state.BaselineRevision, StringComparison.Ordinal)
                    || !string.Equals(priorLatest, state.LatestRevision, StringComparison.Ordinal);

                if (meaningful)
                {
                    changes.Add(new SessionConflictChange(session.ConnectionId, state));
                }
            }

            return Task.FromResult<IReadOnlyList<SessionConflictChange>>(changes);
        }
    }

    public Task<ConflictMutationResult> RecalculateForSessionAsync(
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult(ConflictMutationResult.NotFound);
        }

        lock (_mutationGate)
        {
            PresenceSession? session = Find(connectionId, cancellationToken);
            if (session is null)
            {
                return Task.FromResult(ConflictMutationResult.NotFound);
            }

            if (session.CurrentResource is null)
            {
                session.ClearConflictContext();
                Upsert(session, cancellationToken);
                return Task.FromResult(ConflictMutationResult.Ok(
                    ToState(session),
                    change: null));
            }

            if (!session.ConflictDetectionAvailable || session.BaselineRevision is null)
            {
                return Task.FromResult(ConflictMutationResult.Ok(ToState(session), change: null));
            }

            ConflictState prior = session.ConflictState;
            ResourceRevision? latest = ResolveLatest(session.CurrentResource.Resource, cancellationToken);
            session.ApplyConflictEvaluation(latest);
            session.TouchSeen(_timeProvider.GetUtcNow());
            Upsert(session, cancellationToken);

            SessionConflictState state = ToState(session);
            SessionConflictChange? change = prior == state.State
                ? null
                : new SessionConflictChange(session.ConnectionId, state);
            return Task.FromResult(ConflictMutationResult.Ok(state, change));
        }
    }

    public Task<SessionConflictState?> GetConflictStateAsync(
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult<SessionConflictState?>(null);
        }

        PresenceSession? session = Find(connectionId, cancellationToken);
        return Task.FromResult(session is null ? null : ToState(session));
    }

    public Task<ConflictMutationResult> RefreshBaselineAsync(
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult(ConflictMutationResult.NotFound);
        }

        lock (_mutationGate)
        {
            PresenceSession? session = Find(connectionId, cancellationToken);
            if (session is null)
            {
                return Task.FromResult(ConflictMutationResult.NotFound);
            }

            if (session.CurrentResource is null)
            {
                return Task.FromResult(ConflictMutationResult.Rejected("Current resource is required."));
            }

            ResourceRevision? revision = ResolveLatest(session.CurrentResource.Resource, cancellationToken);
            if (revision is null)
            {
                session.MarkConflictDetectionUnavailable();
                session.TouchSeen(_timeProvider.GetUtcNow());
                Upsert(session, cancellationToken);
                SessionConflictState unavailable = ToState(session);
                return Task.FromResult(ConflictMutationResult.Ok(
                    unavailable,
                    new SessionConflictChange(session.ConnectionId, unavailable)));
            }

            session.CaptureBaseline(revision);
            session.TouchSeen(_timeProvider.GetUtcNow());
            Upsert(session, cancellationToken);

            SessionConflictState state = ToState(session);
            return Task.FromResult(ConflictMutationResult.Ok(
                state,
                new SessionConflictChange(session.ConnectionId, state)));
        }
    }

    public Task<ConflictMutationResult> ClearSessionConflictAsync(
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult(ConflictMutationResult.NotFound);
        }

        lock (_mutationGate)
        {
            PresenceSession? session = Find(connectionId, cancellationToken);
            if (session is null)
            {
                return Task.FromResult(ConflictMutationResult.NotFound);
            }

            ConflictState prior = session.ConflictState;
            bool priorAvailable = session.ConflictDetectionAvailable;
            session.ClearConflictContext();
            session.TouchSeen(_timeProvider.GetUtcNow());
            Upsert(session, cancellationToken);

            SessionConflictState state = ToState(session);
            SessionConflictChange? change = prior != ConflictState.None || priorAvailable
                ? new SessionConflictChange(session.ConnectionId, state)
                : null;
            return Task.FromResult(ConflictMutationResult.Ok(state, change));
        }
    }

    private PresenceSession? Find(string connectionId, CancellationToken cancellationToken) =>
        _store.FindByConnectionIdAsync(connectionId, cancellationToken).GetAwaiter().GetResult();

    private void Upsert(PresenceSession session, CancellationToken cancellationToken) =>
        _store.UpsertSessionAsync(session, cancellationToken).GetAwaiter().GetResult();

    private ResourceRevision? ResolveLatest(CollaborationResource resource, CancellationToken cancellationToken)
    {
        try
        {
            return _revisionResolver
                .TryResolveAsync(resource, cancellationToken)
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "UMBFY Collaboration failed to resolve revision for {ResourceKey}. Conflict detection unavailable.",
                resource.Key);
            return null;
        }
    }

    private SessionConflictState ToState(PresenceSession session) =>
        new(
            session.ConnectionId,
            session.CurrentResource,
            session.ConflictState,
            session.ConflictDetectionAvailable,
            session.BaselineRevision?.Value,
            session.LastKnownLatestRevision?.Value,
            session.HasUnsavedChanges,
            _timeProvider.GetUtcNow());
}
