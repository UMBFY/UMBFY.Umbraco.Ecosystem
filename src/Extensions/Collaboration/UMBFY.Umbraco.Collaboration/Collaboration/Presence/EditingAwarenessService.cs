using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Per-session editing awareness. No SignalR dependency.
/// </summary>
public sealed class EditingAwarenessService : IEditingAwarenessService
{
    private readonly IPresenceStore _store;
    private readonly ICollaborationResourceResolver _resolver;
    private readonly TimeProvider _timeProvider;
    private readonly object _mutationGate = new();

    public EditingAwarenessService(
        IPresenceStore store,
        ICollaborationResourceResolver resolver,
        TimeProvider? timeProvider = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public ResourceActivity? TryGetSessionActivity(string connectionId)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return null;
        }

        lock (_mutationGate)
        {
            PresenceSession? session = _store.FindByConnectionIdAsync(connectionId, CancellationToken.None)
                .GetAwaiter()
                .GetResult();
            if (session?.CurrentResource is null)
            {
                return null;
            }

            return session.ResourceActivity;
        }
    }

    public Task<EditingAwarenessMutationResult> SetActivityAsync(
        string connectionId,
        ResourceActivity activity,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult(EditingAwarenessMutationResult.NotFound);
        }

        if (!Enum.IsDefined(activity))
        {
            return Task.FromResult(EditingAwarenessMutationResult.Rejected("Invalid activity."));
        }

        // COL-04 only exposes Viewing / Editing / UnsavedChanges.
        if (activity is not (ResourceActivity.Viewing or ResourceActivity.Editing or ResourceActivity.UnsavedChanges))
        {
            return Task.FromResult(EditingAwarenessMutationResult.Rejected("Activity is not supported."));
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        lock (_mutationGate)
        {
            PresenceSession? session = _store.FindByConnectionIdAsync(connectionId, cancellationToken)
                .GetAwaiter()
                .GetResult();
            if (session is null)
            {
                return Task.FromResult(EditingAwarenessMutationResult.NotFound);
            }

            if (session.CurrentResource is null)
            {
                return Task.FromResult(EditingAwarenessMutationResult.Rejected("Current resource is required."));
            }

            ResourceActivity priorAggregated = AggregateActivityForUser(
                session.CurrentResource.ResourceKey,
                session.UserKey,
                cancellationToken);

            if (session.ResourceActivity == activity)
            {
                return Task.FromResult(EditingAwarenessMutationResult.Ok(
                    change: null,
                    BuildSnapshot(session.CurrentResource, cancellationToken)));
            }

            session.SetResourceActivity(activity);
            session.TouchSeen(now);
            _store.UpsertSessionAsync(session, cancellationToken).GetAwaiter().GetResult();

            ResourceActivity currentAggregated = AggregateActivityForUser(
                session.CurrentResource.ResourceKey,
                session.UserKey,
                cancellationToken);

            ResourceActivityChange? change = null;
            if (priorAggregated != currentAggregated)
            {
                change = new ResourceActivityChange(
                    ResourceActivityChangeKind.ActivityChanged,
                    session.CurrentResource,
                    session.User,
                    currentAggregated,
                    currentAggregated == ResourceActivity.UnsavedChanges,
                    AggregateCollaborators(session.CurrentResource.ResourceKey, cancellationToken));
            }

            return Task.FromResult(EditingAwarenessMutationResult.Ok(
                change,
                BuildSnapshot(session.CurrentResource, cancellationToken)));
        }
    }

    public Task<EditingAwarenessMutationResult> ClearActivityAsync(
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult(EditingAwarenessMutationResult.NotFound);
        }

        return SetActivityAsync(connectionId, ResourceActivity.Viewing, cancellationToken);
    }

    public Task<ResourceAwarenessSnapshot> GetResourceAwarenessAsync(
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

        return Task.FromResult(BuildSnapshot(resolved, cancellationToken));
    }

    public IReadOnlyList<ResourceActivityChange> CreateActivityClearChanges(IEnumerable<PresenceSession> removedSessions)
    {
        ArgumentNullException.ThrowIfNull(removedSessions);
        PresenceSession[] removed = removedSessions.ToArray();
        HashSet<string> excludedConnections = new(StringComparer.Ordinal);
        foreach (PresenceSession session in removed)
        {
            excludedConnections.Add(session.ConnectionId);
        }

        List<ResourceActivityChange> changes = new();

        foreach (IGrouping<string, PresenceSession> byResource in removed
                     .Where(s => s.CurrentResource is not null)
                     .GroupBy(s => s.CurrentResource!.ResourceKey, StringComparer.OrdinalIgnoreCase))
        {
            ResolvedResourcePresence resource = byResource.First().CurrentResource!;
            foreach (IGrouping<string, PresenceSession> byUser in byResource.GroupBy(
                         s => s.UserKey,
                         StringComparer.OrdinalIgnoreCase))
            {
                CollaborationUser user = byUser.First().User;
                IReadOnlyList<PresenceSession> remainingSessions = SessionsForUserOnResource(
                    resource.ResourceKey,
                    user.Id,
                    excludedConnections,
                    CancellationToken.None);

                IReadOnlyList<ResourceCollaborator> collaborators =
                    AggregateCollaborators(resource.ResourceKey, CancellationToken.None, excludedConnections);

                if (remainingSessions.Count == 0)
                {
                    changes.Add(new ResourceActivityChange(
                        ResourceActivityChangeKind.ActivityCleared,
                        resource,
                        user,
                        ResourceActivity.Viewing,
                        false,
                        collaborators));
                    continue;
                }

                ResourceActivity remaining = Strongest(remainingSessions.Select(s => s.ResourceActivity));
                ResourceActivity priorAggregated = Strongest(
                    remainingSessions.Select(s => s.ResourceActivity).Concat(byUser.Select(s => s.ResourceActivity)));
                if (remaining != priorAggregated)
                {
                    changes.Add(new ResourceActivityChange(
                        ResourceActivityChangeKind.ActivityChanged,
                        resource,
                        user,
                        remaining,
                        remaining == ResourceActivity.UnsavedChanges,
                        collaborators));
                }
            }
        }

        return changes;
    }

    public IReadOnlyList<ResourceActivityChange> PreviewLeaveChanges(string connectionId) =>
        PreviewResourceTransition(connectionId, nextResourceKey: null);

    public IReadOnlyList<ResourceActivityChange> PreviewResourceTransition(
        string connectionId,
        string? nextResourceKey)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Array.Empty<ResourceActivityChange>();
        }

        PresenceSession? session = _store.FindByConnectionIdAsync(connectionId, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        if (session?.CurrentResource is null)
        {
            return Array.Empty<ResourceActivityChange>();
        }

        if (nextResourceKey is not null
            && string.Equals(session.CurrentResource.ResourceKey, nextResourceKey, StringComparison.OrdinalIgnoreCase))
        {
            return Array.Empty<ResourceActivityChange>();
        }

        return CreateActivityClearChanges(new[] { session });
    }

    private ResourceAwarenessSnapshot BuildSnapshot(
        ResolvedResourcePresence resource,
        CancellationToken cancellationToken) =>
        new(resource, AggregateCollaborators(resource.ResourceKey, cancellationToken), _timeProvider.GetUtcNow());

    private IReadOnlyList<ResourceCollaborator> AggregateCollaborators(
        string resourceKey,
        CancellationToken cancellationToken,
        IReadOnlySet<string>? excludeConnectionIds = null)
    {
        IReadOnlyList<PresenceSession> sessions = _store
            .GetSessionsForResourceAsync(resourceKey, cancellationToken)
            .GetAwaiter()
            .GetResult();

        return sessions
            .Where(s => s.CurrentResource is not null)
            .Where(s => excludeConnectionIds is null || !excludeConnectionIds.Contains(s.ConnectionId))
            .GroupBy(s => s.UserKey, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                ResourceActivity activity = Strongest(g.Select(s => s.ResourceActivity));
                string status = g.Any(s => s.IsActive) ? "Online" : "Away";
                return new ResourceCollaborator(
                    g.First().User,
                    activity,
                    activity == ResourceActivity.UnsavedChanges,
                    g.Count(),
                    status);
            })
            .OrderBy(c => c.User.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private IReadOnlyList<PresenceSession> SessionsForUserOnResource(
        string resourceKey,
        string userKey,
        IReadOnlySet<string>? excludeConnectionIds,
        CancellationToken cancellationToken)
    {
        return _store
            .GetSessionsForResourceAsync(resourceKey, cancellationToken)
            .GetAwaiter()
            .GetResult()
            .Where(s => string.Equals(s.UserKey, userKey, StringComparison.OrdinalIgnoreCase))
            .Where(s => excludeConnectionIds is null || !excludeConnectionIds.Contains(s.ConnectionId))
            .ToArray();
    }

    private ResourceActivity AggregateActivityForUser(
        string resourceKey,
        string userKey,
        CancellationToken cancellationToken)
    {
        IEnumerable<ResourceActivity> activities = SessionsForUserOnResource(
                resourceKey,
                userKey,
                excludeConnectionIds: null,
                cancellationToken)
            .Select(s => s.ResourceActivity);

        return Strongest(activities);
    }

    public static ResourceActivity Strongest(IEnumerable<ResourceActivity> activities)
    {
        ResourceActivity strongest = ResourceActivity.Viewing;
        foreach (ResourceActivity activity in activities)
        {
            if (Rank(activity) > Rank(strongest))
            {
                strongest = activity;
            }
        }

        return strongest;
    }

    private static int Rank(ResourceActivity activity) =>
        activity switch
        {
            ResourceActivity.UnsavedChanges => 3,
            ResourceActivity.Editing => 2,
            ResourceActivity.Viewing => 1,
            _ => 0,
        };
}
