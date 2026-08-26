using UMBFY.Umbraco.Collaboration.Domain;

namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Internal transport connection session for presence aggregation.
/// Not exposed to other backoffice users.
/// </summary>
public sealed class PresenceSession
{
    public PresenceSession(
        string sessionId,
        CollaborationUser user,
        string connectionId,
        DateTimeOffset connectedAt,
        DateTimeOffset lastSeenAt,
        DateTimeOffset lastActiveAt,
        bool isActive)
    {
        SessionId = Ensure.NotEmpty(sessionId, nameof(sessionId));
        User = user ?? throw new ArgumentNullException(nameof(user));
        ConnectionId = Ensure.NotEmpty(connectionId, nameof(connectionId));

        if (connectedAt == default)
        {
            throw new ArgumentException("Connected time must be specified.", nameof(connectedAt));
        }

        if (lastSeenAt == default)
        {
            throw new ArgumentException("Last seen time must be specified.", nameof(lastSeenAt));
        }

        if (lastActiveAt == default)
        {
            throw new ArgumentException("Last active time must be specified.", nameof(lastActiveAt));
        }

        ConnectedAt = connectedAt;
        LastSeenAt = lastSeenAt;
        LastActiveAt = lastActiveAt;
        IsActive = isActive;
    }

    public string SessionId { get; }

    public CollaborationUser User { get; }

    public string UserKey => User.Id;

    public string ConnectionId { get; }

    public DateTimeOffset ConnectedAt { get; }

    public DateTimeOffset LastSeenAt { get; private set; }

    public DateTimeOffset LastActiveAt { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Per-session resource context (COL-03). Not a user-level CurrentResource.</summary>
    public ResolvedResourcePresence? CurrentResource { get; private set; }

    /// <summary>Per-session resource activity (COL-04).</summary>
    public ResourceActivity ResourceActivity { get; private set; } = ResourceActivity.Viewing;

    public bool HasUnsavedChanges => ResourceActivity == ResourceActivity.UnsavedChanges;

    /// <summary>Server-owned baseline revision for this session's current resource (COL-06).</summary>
    public ResourceRevision? BaselineRevision { get; private set; }

    /// <summary>False when revision resolution failed for this session resource.</summary>
    public bool ConflictDetectionAvailable { get; private set; }

    /// <summary>Per-session conflict awareness (COL-06).</summary>
    public ConflictState ConflictState { get; private set; } = ConflictState.None;

    /// <summary>Latest server revision observed during conflict evaluation (ephemeral, not authoritative history).</summary>
    public ResourceRevision? LastKnownLatestRevision { get; private set; }

    public void TouchSeen(DateTimeOffset seenAt)
    {
        if (seenAt == default)
        {
            throw new ArgumentException("Seen time must be specified.", nameof(seenAt));
        }

        if (seenAt > LastSeenAt)
        {
            LastSeenAt = seenAt;
        }
    }

    public void MarkActive(DateTimeOffset activeAt)
    {
        if (activeAt == default)
        {
            throw new ArgumentException("Active time must be specified.", nameof(activeAt));
        }

        IsActive = true;
        if (activeAt > LastActiveAt)
        {
            LastActiveAt = activeAt;
        }

        TouchSeen(activeAt);
    }

    public void MarkInactive(DateTimeOffset seenAt)
    {
        IsActive = false;
        TouchSeen(seenAt);
    }

    public void SetCurrentResource(ResolvedResourcePresence? resource)
    {
        bool sameResource = CurrentResource is not null
            && resource is not null
            && string.Equals(CurrentResource.ResourceKey, resource.ResourceKey, StringComparison.OrdinalIgnoreCase);

        CurrentResource = resource;
        // Entering a different resource (or clearing) resets editing awareness for this session.
        // Same-resource metadata refresh must not wipe UnsavedChanges/Editing.
        if (!sameResource)
        {
            ResourceActivity = ResourceActivity.Viewing;
            ClearConflictContext();
        }
    }

    public void SetResourceActivity(ResourceActivity activity)
    {
        if (CurrentResource is null)
        {
            throw new InvalidOperationException("Cannot set resource activity without a current resource.");
        }

        if (!Enum.IsDefined(activity))
        {
            throw new ArgumentOutOfRangeException(nameof(activity));
        }

        ResourceActivity = activity;
    }

    public void ClearConflictContext()
    {
        BaselineRevision = null;
        LastKnownLatestRevision = null;
        ConflictDetectionAvailable = false;
        ConflictState = ConflictState.None;
    }

    public void CaptureBaseline(ResourceRevision revision)
    {
        ArgumentNullException.ThrowIfNull(revision);
        BaselineRevision = revision;
        LastKnownLatestRevision = revision;
        ConflictDetectionAvailable = true;
        ConflictState = ConflictState.None;
    }

    public void MarkConflictDetectionUnavailable()
    {
        BaselineRevision = null;
        LastKnownLatestRevision = null;
        ConflictDetectionAvailable = false;
        ConflictState = ConflictState.None;
    }

    /// <summary>
    /// Evaluates stale state against an authoritative latest revision.
    /// Does not advance the baseline. Equality only — no ordering.
    /// </summary>
    public ConflictState ApplyConflictEvaluation(ResourceRevision? latestRevision)
    {
        if (latestRevision is null)
        {
            ConflictDetectionAvailable = false;
            ConflictState = ConflictState.None;
            LastKnownLatestRevision = null;
            return ConflictState;
        }

        LastKnownLatestRevision = latestRevision;

        if (!ConflictDetectionAvailable || BaselineRevision is null)
        {
            ConflictDetectionAvailable = false;
            ConflictState = ConflictState.None;
            return ConflictState;
        }

        if (BaselineRevision.Equals(latestRevision))
        {
            ConflictState = ConflictState.None;
            return ConflictState;
        }

        ConflictState = HasUnsavedChanges
            ? ConflictState.ConflictRisk
            : ConflictState.RemoteChangeAvailable;
        return ConflictState;
    }

    /// <summary>
    /// Restores ephemeral conflict/activity fields when hydrating from a distributed store.
    /// Does not invent revisions — callers must supply previously captured tokens only.
    /// </summary>
    public void RestoreDistributedState(
        ResourceActivity activity,
        ResourceRevision? baselineRevision,
        ResourceRevision? lastKnownLatestRevision,
        bool conflictDetectionAvailable,
        ConflictState conflictState)
    {
        if (CurrentResource is null)
        {
            ResourceActivity = ResourceActivity.Viewing;
            ClearConflictContext();
            return;
        }

        if (!Enum.IsDefined(activity))
        {
            throw new ArgumentOutOfRangeException(nameof(activity));
        }

        if (!Enum.IsDefined(conflictState))
        {
            throw new ArgumentOutOfRangeException(nameof(conflictState));
        }

        ResourceActivity = activity;
        BaselineRevision = baselineRevision;
        LastKnownLatestRevision = lastKnownLatestRevision;
        ConflictDetectionAvailable = conflictDetectionAvailable && baselineRevision is not null;
        ConflictState = ConflictDetectionAvailable ? conflictState : ConflictState.None;
    }
}
