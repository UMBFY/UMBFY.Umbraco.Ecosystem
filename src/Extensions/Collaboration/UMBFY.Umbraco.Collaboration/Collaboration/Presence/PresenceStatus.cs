using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Presence;

public sealed record PresenceStatus
{
    public PresenceStatus(
        CollaborationUser user,
        PresenceActivity activity,
        CollaborationResource? resource,
        DateTimeOffset updatedAt)
    {
        User = user ?? throw new ArgumentNullException(nameof(user));
        Activity = activity;

        if (updatedAt == default)
        {
            throw new ArgumentException("Presence update time must be specified.", nameof(updatedAt));
        }

        Resource = resource;
        UpdatedAt = updatedAt;
    }

    public CollaborationUser User { get; }

    public PresenceActivity Activity { get; }

    public CollaborationResource? Resource { get; }

    public DateTimeOffset UpdatedAt { get; }
}
