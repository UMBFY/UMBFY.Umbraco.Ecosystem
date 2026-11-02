using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPaymentCatalogProvider
{
    string ProviderName { get; }

    PaymentProviderMode Mode { get; }

    Task<PaymentCatalogConnectionResult> TestConnectionAsync(CancellationToken cancellationToken = default);

    Task<PaymentCatalogEnsureProductResult> EnsureProductAsync(
        PaymentCatalogEnsureProductRequest request,
        CancellationToken cancellationToken = default);

    Task<PaymentCatalogEnsurePriceResult> EnsurePriceAsync(
        PaymentCatalogEnsurePriceRequest request,
        CancellationToken cancellationToken = default);
}

public sealed class PaymentCatalogEnsureProductRequest
{
    public required Guid ProductId { get; init; }

    public required string Code { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public required string IdempotencyKey { get; init; }

    public string? ExistingProviderProductReference { get; init; }
}

public sealed class PaymentCatalogEnsureProductResult
{
    public bool Succeeded { get; init; }

    public string? ProviderProductReference { get; init; }

    public string? ErrorCategory { get; init; }

    public string? SafeErrorMessage { get; init; }
}

public sealed class PaymentCatalogEnsurePriceRequest
{
    public required Guid PriceId { get; init; }

    public required Guid ProductId { get; init; }

    public required string ProviderProductReference { get; init; }

    public required string Currency { get; init; }

    public required long AmountMinor { get; init; }

    public required string BillingInterval { get; init; }

    public required string IdempotencyKey { get; init; }

    public string? ExistingProviderPriceReference { get; init; }
}

public sealed class PaymentCatalogEnsurePriceResult
{
    public bool Succeeded { get; init; }

    public string? ProviderPriceReference { get; init; }

    public string? ErrorCategory { get; init; }

    public string? SafeErrorMessage { get; init; }
}

public sealed class PaymentCatalogConnectionResult
{
    public required string Result { get; init; }

    public string? Detail { get; init; }
}
