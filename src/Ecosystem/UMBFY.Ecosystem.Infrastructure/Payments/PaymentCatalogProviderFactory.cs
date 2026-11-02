using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Payments;

public sealed class PaymentCatalogProviderFactory
{
    private readonly IServiceProvider _services;
    private readonly EcosystemCommerceOptions _options;

    public PaymentCatalogProviderFactory(
        IServiceProvider services,
        IOptions<EcosystemCommerceOptions> options)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    public IPaymentCatalogProvider Resolve() =>
        string.Equals(_options.Provider, "Stripe", StringComparison.OrdinalIgnoreCase)
            ? _services.GetRequiredService<StripePaymentCatalogProvider>()
            : _services.GetRequiredService<TestPaymentCatalogProvider>();

    public IPaymentCatalogProvider Resolve(string provider)
    {
        if (string.IsNullOrWhiteSpace(provider)
            || string.Equals(provider, "Test", StringComparison.OrdinalIgnoreCase))
        {
            return _services.GetRequiredService<TestPaymentCatalogProvider>();
        }

        if (string.Equals(provider, "Stripe", StringComparison.OrdinalIgnoreCase))
        {
            return _services.GetRequiredService<StripePaymentCatalogProvider>();
        }

        throw new ArgumentException($"Unknown payment catalog provider '{provider}'.", nameof(provider));
    }
}
