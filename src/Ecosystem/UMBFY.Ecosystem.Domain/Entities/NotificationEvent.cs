using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class NotificationEvent
{
    public Guid Id { get; set; }

    public required string EventType { get; set; }

    public Guid? OrganizationId { get; set; }

    public Guid? UserId { get; set; }

    public Guid? InstallationId { get; set; }

    public string? PackageId { get; set; }

    public string? RelatedEntityType { get; set; }

    public string? RelatedEntityId { get; set; }

    public DateTimeOffset OccurredUtc { get; set; }

    public string? CorrelationId { get; set; }

    public string PayloadJson { get; set; } = "{}";

    public int PayloadVersion { get; set; } = 1;

    public required string DedupeKey { get; set; }

    public NotificationLifecycleStatus Status { get; set; } = NotificationLifecycleStatus.Pending;

    public int AttemptCount { get; set; }

    public NotificationFailureCategory? LastErrorCategory { get; set; }

    public string? LastError { get; set; }

    public DateTimeOffset? LastAttemptUtc { get; set; }

    public DateTimeOffset? DeliveredUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public ICollection<NotificationDelivery> Deliveries { get; set; } = new List<NotificationDelivery>();
}
