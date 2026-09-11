using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPaymentProvider
{
    string ProviderName { get; }

    Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        CreateCheckoutSessionRequest request,
        CancellationToken cancellationToken = default);

    Task<PaymentWebhookResult> ParseAndValidateWebhookAsync(
        PaymentWebhookRequest request,
        CancellationToken cancellationToken = default);

    Task CancelSubscriptionAsync(
        CancelProviderSubscriptionRequest request,
        CancellationToken cancellationToken = default);
}
