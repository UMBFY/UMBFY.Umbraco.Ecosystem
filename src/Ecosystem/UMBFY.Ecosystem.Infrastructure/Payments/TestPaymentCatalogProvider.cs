using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Infrastructure.Payments;

public sealed class TestPaymentCatalogProvider : IPaymentCatalogProvider
{
    public string ProviderName => "Test";

    public PaymentProviderMode Mode => PaymentProviderMode.Test;

    public Task<PaymentCatalogConnectionResult> TestConnectionAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new PaymentCatalogConnectionResult
        {
            Result = "Connected",
            Detail = "Test payment catalog provider is always available outside Production commerce.",
        });
    }

    public Task<PaymentCatalogEnsureProductResult> EnsureProductAsync(
        PaymentCatalogEnsureProductRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        string reference = string.IsNullOrWhiteSpace(request.ExistingProviderProductReference)
            ? $"test_prod_{request.ProductId:N}"
            : request.ExistingProviderProductReference;

        return Task.FromResult(new PaymentCatalogEnsureProductResult
        {
            Succeeded = true,
            ProviderProductReference = reference,
        });
    }

    public Task<PaymentCatalogEnsurePriceResult> EnsurePriceAsync(
        PaymentCatalogEnsurePriceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        string reference = string.IsNullOrWhiteSpace(request.ExistingProviderPriceReference)
            ? $"test_price_{request.PriceId:N}"
            : request.ExistingProviderPriceReference;

        return Task.FromResult(new PaymentCatalogEnsurePriceResult
        {
            Succeeded = true,
            ProviderPriceReference = reference,
        });
    }
}
