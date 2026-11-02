using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Payments;

public sealed class PaymentProviderFactory
{
    private readonly IServiceProvider _services;
    private readonly EcosystemCommerceOptions _options;

    public PaymentProviderFactory(IServiceProvider services, IOptions<EcosystemCommerceOptions> options)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    public IPaymentProvider Resolve() =>
        string.Equals(_options.Provider, "Stripe", StringComparison.OrdinalIgnoreCase)
            ? _services.GetRequiredService<StripePaymentProvider>()
            : _services.GetRequiredService<TestPaymentProvider>();
}
