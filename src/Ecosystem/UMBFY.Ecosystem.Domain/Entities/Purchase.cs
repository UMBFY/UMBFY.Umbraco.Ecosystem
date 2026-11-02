using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class Purchase
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid ProductId { get; set; }

    public Guid PlanId { get; set; }

    public Guid PriceId { get; set; }

    public PurchaseStatus Status { get; set; } = PurchaseStatus.Pending;

    public DateTimeOffset? PurchasedUtc { get; set; }

    public PaymentProviderKind Provider { get; set; }

    public string? ProviderReference { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
