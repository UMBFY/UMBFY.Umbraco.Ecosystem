using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class ProcessedPaymentEvent
{
    public Guid Id { get; set; }

    public PaymentProviderKind Provider { get; set; }

    public required string ProviderEventId { get; set; }

    public required string EventType { get; set; }

    public string? PayloadHash { get; set; }

    public DateTimeOffset ProcessedUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }
}
