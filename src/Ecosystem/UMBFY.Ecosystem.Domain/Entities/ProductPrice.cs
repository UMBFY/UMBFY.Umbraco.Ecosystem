using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class ProductPrice
{
    public Guid Id { get; set; }

    public Guid PlanId { get; set; }

    public required string Currency { get; set; }

    public long AmountMinor { get; set; }

    public BillingInterval BillingInterval { get; set; }

    public string? ProviderPriceReference { get; set; }

    public ProductPriceStatus Status { get; set; } = ProductPriceStatus.Active;

    public DateTimeOffset EffectiveFromUtc { get; set; }

    public DateTimeOffset? EffectiveUntilUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
