using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Per-session resource presence business rules. No SignalR dependency.
/// </summary>
public sealed class ResourcePresenceService : IResourcePresenceService
{
    private readonly IPresenceStore _store;
    private readonly ICollaborationResourceResolver _resolver;
    private readonly TimeProvider _timeProvider;
    private readonly object _mutationGate = new();

    public ResourcePresenceService(
        IPresenceStore store,
        ICollaborationResourceResolver resolver,
        TimeProvider? timeProvider = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<ResourcePresenceMutationResult> SetSessionResourceAsync(
        string connectionId,
        ResourcePresenceClaim claim,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult(ResourcePresenceMutationResult.NotFound);
        }

        ArgumentNullException.ThrowIfNull(claim);
        ResourcePresenceClaim.ValidateBounds(claim);

        ResourceResolutionResult resolution = _resolver.ResolveClaim(claim);
        if (!resolution.Success || resolution.Resource is null)
        {
            return Task.FromResult(ResourcePresenceMutationResult.Rejected(resolution.Error ?? "Invalid resource."));
        }

        ResolvedResourcePresence target = resolution.Resource;
        DateTimeOffset now = _timeProvider.GetUtcNow();
        List<ResourcePresenceChange> changes = new();

        lock (_mutationGate)
        {
            PresenceSession? session = _store.FindByConnectionIdAsync(connectionId, cancellationToken)
                .GetAwaiter()
                .GetResult();
            if (session is null)
            {
                return Task.FromResult(ResourcePresenceMutationResult.NotFound);
            }

            ResolvedResourcePresence? previous = session.CurrentResource;
            if (previous is not null
                && string.Equals(previous.ResourceKey, target.ResourceKey, StringComparison.OrdinalIgnoreCase))
            {
                // Same resource — no spam. Refresh metadata if server name improved.
                if (!string.Equals(previous.DisplayName, target.DisplayName, StringComparison.Ordinal))
                {
                    session.SetCurrentResource(target);
                    session.TouchSeen(now);
                    _store.UpsertSessionAsync(session, cancellationToken).GetAwaiter().GetResult();
                }

                ResourcePresenceSnapshot unchanged = BuildSnapshot(target, cancellationToken);
                return Task.FromResult(ResourcePresenceMutationResult.Ok(Array.Empty<ResourcePresenceChange>(), unchanged));
            }

            if (previous is not null)
            {
                session.SetCurrentResource(null);
                _store.UpsertSessionAsync(session, cancellationToken).GetAwaiter().GetResult();

                IReadOnlyList<PresenceSession> remainingOnPrevious = _store
                    .GetSessionsForResourceAsync(previous.ResourceKey, cancellationToken)
                    .GetAwaiter()
                    .GetResult();
                bool userStillOnPrevious = remainingOnPrevious.Any(s =>
                    string.Equals(s.UserKey, session.UserKey, StringComparison.OrdinalIgnoreCase));

                if (!userStillOnPrevious)
                {
                    ResourcePresenceChange? leave = BuildUserChange(
                        ResourcePresenceChangeKind.UserLeftResource,
                        previous,
                        session.User,
                        cancellationToken);
                    if (leave is not null)
                    {
                        changes.Add(leave);
                    }
                }
            }

            session.SetCurrentResource(target);
            session.TouchSeen(now);
            _store.UpsertSessionAsync(session, cancellationToken).GetAwaiter().GetResult();

            IReadOnlyList<PresenceSession> onResource = _store
                .GetSessionsForResourceAsync(target.ResourceKey, cancellationToken)
                .GetAwaiter()
                .GetResult();
            int userSessionCount = onResource.Count(s =>
                string.Equals(s.UserKey, session.UserKey, StringComparison.OrdinalIgnoreCase));

            if (userSessionCount == 1)
            {
                ResourcePresenceChange? enter = BuildUserChange(
                    ResourcePresenceChangeKind.UserEnteredResource,
                    target,
                    session.User,
                    cancellationToken);
                if (enter is not null)
                {
                    changes.Add(enter);
                }
            }

            ResourcePresenceSnapshot snapshot = BuildSnapshot(target, cancellationToken);
            return Task.FromResult(ResourcePresenceMutationResult.Ok(changes, snapshot));
        }
    }

    public Task<ResourcePresenceMutationResult> ClearSessionResourceAsync(
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult(ResourcePresenceMutationResult.NotFound);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        lock (_mutationGate)
        {
            PresenceSession? session = _store.FindByConnectionIdAsync(connectionId, cancellationToken)
                .GetAwaiter()
                .GetResult();
            if (session is null)
            {
                return Task.FromResult(ResourcePresenceMutationResult.NotFound);
            }

            ResolvedResourcePresence? previous = session.CurrentResource;
            if (previous is null)
            {
                return Task.FromResult(ResourcePresenceMutationResult.Ok(
                    Array.Empty<ResourcePresenceChange>(),
                    null));
            }

            session.SetCurrentResource(null);
            session.TouchSeen(now);
            _store.UpsertSessionAsync(session, cancellationToken).GetAwaiter().GetResult();

            List<ResourcePresenceChange> changes = new();
            IReadOnlyList<PresenceSession> remainingOnResource = _store
                .GetSessionsForResourceAsync(previous.ResourceKey, cancellationToken)
                .GetAwaiter()
                .GetResult();
            bool userStillPresent = remainingOnResource.Any(s =>
                string.Equals(s.UserKey, session.UserKey, StringComparison.OrdinalIgnoreCase));

            if (!userStillPresent)
            {
                ResourcePresenceChange? leave = BuildUserChange(
                    ResourcePresenceChangeKind.UserLeftResource,
                    previous,
                    session.User,
                    cancellationToken);
                if (leave is not null)
                {
                    changes.Add(leave);
                }
            }

            return Task.FromResult(ResourcePresenceMutationResult.Ok(changes, null));
        }
    }

    public Task<IReadOnlyList<ResourcePresenceUser>> GetUsersForResourceAsync(
        string resourceKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(AggregateUsers(resourceKey, cancellationToken));
    }

    public Task<ResourcePresenceSnapshot> GetResourcePresenceSnapshotAsync(
        string resourceKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_resolver.TryResolve(resourceKey, out CollaborationResource resource))
        {
            throw new ArgumentException("Invalid resource key.", nameof(resourceKey));
        }

        ResolvedResourcePresence resolved = new(resource, displayName: null);
        IReadOnlyList<PresenceSession> sessions = _store
            .GetSessionsForResourceAsync(resource.Key, cancellationToken)
            .GetAwaiter()
            .GetResult();
        if (sessions.Count > 0 && sessions[0].CurrentResource is not null)
        {
            resolved = sessions[0].CurrentResource!;
        }

        return Task.FromResult(new ResourcePresenceSnapshot(
            resolved,
            AggregateUsers(resource.Key, cancellationToken),
            _timeProvider.GetUtcNow()));
    }

    public IReadOnlyList<ResourcePresenceChange> CreateLeaveChanges(IEnumerable<PresenceSession> removedSessions)
    {
        ArgumentNullException.ThrowIfNull(removedSessions);

        List<ResourcePresenceChange> changes = new();
        foreach (IGrouping<string, PresenceSession> byResource in removedSessions
                     .Where(s => s.CurrentResource is not null)
                     .GroupBy(s => s.CurrentResource!.ResourceKey, StringComparer.OrdinalIgnoreCase))
        {
            ResolvedResourcePresence resource = byResource.First().CurrentResource!;
            foreach (IGrouping<string, PresenceSession> byUser in byResource.GroupBy(
                         s => s.UserKey,
                         StringComparer.OrdinalIgnoreCase))
            {
                CollaborationUser user = byUser.First().User;
                IReadOnlyList<PresenceSession> remaining = _store
                    .GetSessionsForResourceAsync(resource.ResourceKey, CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();
                bool stillPresent = remaining.Any(s =>
                    string.Equals(s.UserKey, user.Id, StringComparison.OrdinalIgnoreCase));
                if (stillPresent)
                {
                    continue;
                }

                ResourcePresenceChange? leave = BuildUserChange(
                    ResourcePresenceChangeKind.UserLeftResource,
                    resource,
                    user,
                    CancellationToken.None);
                if (leave is not null)
                {
                    changes.Add(leave);
                }
            }
        }

        return changes;
    }

    private ResourcePresenceSnapshot BuildSnapshot(ResolvedResourcePresence resource, CancellationToken cancellationToken) =>
        new(resource, AggregateUsers(resource.ResourceKey, cancellationToken), _timeProvider.GetUtcNow());

    private IReadOnlyList<ResourcePresenceUser> AggregateUsers(string resourceKey, CancellationToken cancellationToken)
    {
        IReadOnlyList<PresenceSession> sessions = _store
            .GetSessionsForResourceAsync(resourceKey, cancellationToken)
            .GetAwaiter()
            .GetResult();

        return sessions
            .Where(s => s.CurrentResource is not null)
            .GroupBy(s => s.UserKey, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                PresenceSession first = g.First();
                return new ResourcePresenceUser(
                    first.User,
                    first.CurrentResource!,
                    SessionCount: g.Count());
            })
            .OrderBy(u => u.User.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private ResourcePresenceChange? BuildUserChange(
        ResourcePresenceChangeKind kind,
        ResolvedResourcePresence resource,
        CollaborationUser user,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ResourcePresenceUser> users = AggregateUsers(resource.ResourceKey, cancellationToken);
        return new ResourcePresenceChange(kind, resource, user, users);
    }
}
