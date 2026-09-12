using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class Invoice
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid? SubscriptionId { get; set; }

    public Guid? PurchaseId { get; set; }

    public PaymentProviderKind Provider { get; set; }

    public string? ProviderInvoiceReference { get; set; }

    public string InvoiceNumber { get; set; } = string.Empty;

    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;

    public string Currency { get; set; } = "GBP";

    public long SubtotalMinor { get; set; }

    public long TaxMinor { get; set; }

    public long DiscountMinor { get; set; }

    public long TotalMinor { get; set; }

    public long AmountPaidMinor { get; set; }

    public long AmountDueMinor { get; set; }

    public long AmountRefundedMinor { get; set; }

    public bool TaxInclusive { get; set; }

    public string? TaxJurisdiction { get; set; }

    public DateTimeOffset? IssuedUtc { get; set; }

    public DateTimeOffset? DueUtc { get; set; }

    public DateTimeOffset? PaidUtc { get; set; }

    public DateTimeOffset? FinalizedUtc { get; set; }

    public string? HostedInvoiceUrl { get; set; }

    public string? ReceiptUrl { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public bool IsFinalized { get; set; }

    public ICollection<InvoiceLine> Lines { get; set; } = new List<InvoiceLine>();
}
