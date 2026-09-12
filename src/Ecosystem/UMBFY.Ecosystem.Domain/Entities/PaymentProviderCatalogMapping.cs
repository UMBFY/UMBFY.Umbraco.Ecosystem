using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>UMBFY catalog item mapped to an external payment-provider catalog object.</summary>
public sealed class PaymentProviderCatalogMapping
{
    public Guid Id { get; set; }

    public required string Provider { get; set; }

    public PaymentProviderMode ProviderMode { get; set; }

    public Guid? ProductId { get; set; }

    public Guid? PriceId { get; set; }

    public string? ProviderProductReference { get; set; }

    public string? ProviderPriceReference { get; set; }

    /// <summary>Stable idempotency key used when creating provider objects.</summary>
    public required string IdempotencyKey { get; set; }

    public ProviderCatalogSyncStatus SyncStatus { get; set; } = ProviderCatalogSyncStatus.Pending;

    public string? LastSyncError { get; set; }

    public DateTimeOffset? LastSyncedUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
