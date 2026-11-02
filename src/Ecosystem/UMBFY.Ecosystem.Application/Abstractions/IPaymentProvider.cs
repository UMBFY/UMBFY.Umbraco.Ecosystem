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

    Task<ProviderInvoiceDto?> GetInvoiceAsync(
        string providerInvoiceReference,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProviderInvoiceDto>> ListInvoicesAsync(
        string? providerCustomerReference,
        int take,
        CancellationToken cancellationToken = default);

    Task<ProviderRefundResult> CreateRefundAsync(
        ProviderRefundRequest request,
        CancellationToken cancellationToken = default);

    Task<ProviderPaymentMethodSessionResult> CreatePaymentMethodUpdateSessionAsync(
        string providerCustomerReference,
        string returnUrl,
        CancellationToken cancellationToken = default);
}
