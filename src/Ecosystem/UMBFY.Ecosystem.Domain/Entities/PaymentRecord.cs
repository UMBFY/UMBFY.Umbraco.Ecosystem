using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class PaymentRecord
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid? InvoiceId { get; set; }

    public Guid? SubscriptionId { get; set; }

    public PaymentProviderKind Provider { get; set; }

    public string? ProviderPaymentReference { get; set; }

    public PaymentRecordStatus Status { get; set; } = PaymentRecordStatus.Pending;

    public long AmountMinor { get; set; }

    public string Currency { get; set; } = "GBP";

    public DateTimeOffset? PaidUtc { get; set; }

    public string? FailureCategory { get; set; }

    public string? PaymentMethodBrand { get; set; }

    public string? PaymentMethodLast4 { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public long AmountRefundedMinor { get; set; }
}
