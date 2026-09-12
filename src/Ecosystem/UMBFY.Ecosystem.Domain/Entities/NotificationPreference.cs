using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class NotificationPreference
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public NotificationCategory Category { get; set; }

    public bool EmailEnabled { get; set; } = true;

    public DateTimeOffset UpdatedUtc { get; set; }
}
