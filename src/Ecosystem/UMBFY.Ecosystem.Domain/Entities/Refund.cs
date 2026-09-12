using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class Refund
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid PaymentId { get; set; }

    public Guid? InvoiceId { get; set; }

    public PaymentProviderKind Provider { get; set; }

    public string? ProviderRefundReference { get; set; }

    public long AmountMinor { get; set; }

    public string Currency { get; set; } = "GBP";

    public string Reason { get; set; } = string.Empty;

    public RefundStatus Status { get; set; } = RefundStatus.Pending;

    public Guid? RequestedByOperatorId { get; set; }

    public DateTimeOffset RequestedUtc { get; set; }

    public DateTimeOffset? CompletedUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
