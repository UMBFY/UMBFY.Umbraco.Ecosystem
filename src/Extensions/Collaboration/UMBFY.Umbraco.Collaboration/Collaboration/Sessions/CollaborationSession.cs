using UMBFY.Umbraco.Collaboration.Domain;

namespace UMBFY.Umbraco.Collaboration.Sessions;

public sealed record CollaborationSession
{
    public CollaborationSession(string sessionId, CollaborationUser user, DateTimeOffset startedAt)
    {
        SessionId = Ensure.NotEmpty(sessionId, nameof(sessionId));
        User = user ?? throw new ArgumentNullException(nameof(user));

        if (startedAt == default)
        {
            throw new ArgumentException("Session start time must be specified.", nameof(startedAt));
        }

        StartedAt = startedAt;
    }

    public string SessionId { get; }

    public CollaborationUser User { get; }

    public DateTimeOffset StartedAt { get; }
}
