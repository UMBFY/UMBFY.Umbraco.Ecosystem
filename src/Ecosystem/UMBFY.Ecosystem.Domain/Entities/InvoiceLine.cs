namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class InvoiceLine
{
    public Guid Id { get; set; }

    public Guid InvoiceId { get; set; }

    public string Description { get; set; } = string.Empty;

    public Guid? ProductId { get; set; }

    public Guid? PlanId { get; set; }

    public int Quantity { get; set; } = 1;

    public long UnitAmountMinor { get; set; }

    public long SubtotalMinor { get; set; }

    public long TaxMinor { get; set; }

    public long DiscountMinor { get; set; }

    public long TotalMinor { get; set; }

    public DateTimeOffset? PeriodStartUtc { get; set; }

    public DateTimeOffset? PeriodEndUtc { get; set; }
}
