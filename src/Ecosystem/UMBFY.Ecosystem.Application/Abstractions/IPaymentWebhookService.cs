using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPaymentWebhookService
{
    Task HandleAsync(PaymentWebhookRequest request, CancellationToken cancellationToken = default);
}
