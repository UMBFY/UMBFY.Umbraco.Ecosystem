using UMBFY.Umbraco.Collaboration.Domain;

namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Aggregated, user-level presence. Connection and session identifiers are omitted.
/// </summary>
public sealed record UserPresence
{
    public UserPresence(
        CollaborationUser user,
        UserPresenceState status,
        DateTimeOffset lastSeenAt,
        DateTimeOffset lastActiveAt,
        int activeSessionCount)
    {
        User = user ?? throw new ArgumentNullException(nameof(user));
        Status = status;

        if (lastSeenAt == default)
        {
            throw new ArgumentException("Last seen time must be specified.", nameof(lastSeenAt));
        }

        if (lastActiveAt == default)
        {
            throw new ArgumentException("Last active time must be specified.", nameof(lastActiveAt));
        }

        if (activeSessionCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(activeSessionCount));
        }

        LastSeenAt = lastSeenAt;
        LastActiveAt = lastActiveAt;
        ActiveSessionCount = activeSessionCount;
    }

    public CollaborationUser User { get; }

    public string UserKey => User.Id;

    public string DisplayName => User.DisplayName;

    public UserPresenceState Status { get; }

    public DateTimeOffset LastSeenAt { get; }

    public DateTimeOffset LastActiveAt { get; }

    public int ActiveSessionCount { get; }
}
