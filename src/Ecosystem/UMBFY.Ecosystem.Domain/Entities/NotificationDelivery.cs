using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class NotificationDelivery
{
    public Guid Id { get; set; }

    public Guid NotificationEventId { get; set; }

    public NotificationEvent? NotificationEvent { get; set; }

    public NotificationChannel Channel { get; set; } = NotificationChannel.Email;

    public required string Recipient { get; set; }

    public required string TemplateKey { get; set; }

    public NotificationDeliveryStatus Status { get; set; } = NotificationDeliveryStatus.Queued;

    public int AttemptCount { get; set; }

    public NotificationFailureCategory? FailureCategory { get; set; }

    public string? FailureDetail { get; set; }

    public string? ProviderMessageId { get; set; }

    public string? CorrelationId { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset? SentUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
