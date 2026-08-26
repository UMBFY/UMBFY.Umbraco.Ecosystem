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
        CurrentResource = resource;
    }
}
