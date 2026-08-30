using UMBFY.Umbraco.Collaboration.Sessions;

namespace UMBFY.Umbraco.Collaboration.Presence;

public sealed record PresenceContext
{
    public PresenceContext(CollaborationSession session, PresenceStatus status)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        Status = status ?? throw new ArgumentNullException(nameof(status));

        if (!string.Equals(session.User.Id, status.User.Id, StringComparison.Ordinal))
        {
            throw new ArgumentException("Presence status must belong to the same user as the session.", nameof(status));
        }
    }

    public CollaborationSession Session { get; }

    public PresenceStatus Status { get; }
}
