using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class CreditNote
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid InvoiceId { get; set; }

    public PaymentProviderKind Provider { get; set; }

    public string? ProviderCreditNoteReference { get; set; }

    public long AmountMinor { get; set; }

    public string Currency { get; set; } = "GBP";

    public CreditNoteStatus Status { get; set; } = CreditNoteStatus.Issued;

    public string? Reason { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
