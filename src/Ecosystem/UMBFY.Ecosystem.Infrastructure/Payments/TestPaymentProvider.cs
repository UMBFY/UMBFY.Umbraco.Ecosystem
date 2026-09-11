using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Payments;

public sealed class TestPaymentProvider : IPaymentProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly EcosystemCommerceOptions _options;

    public TestPaymentProvider(IOptions<EcosystemCommerceOptions> options)
    {
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    public string ProviderName => "Test";

    public Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        CreateCheckoutSessionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string sessionRef = request.CheckoutSessionId.ToString("N");
        string separator = request.SuccessUrl.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        string checkoutUrl =
            $"{request.SuccessUrl}{separator}checkoutSessionId={request.CheckoutSessionId}&testCheckout=1";

        return Task.FromResult(new CheckoutSessionResult
        {
            ProviderSessionReference = sessionRef,
            CheckoutUrl = checkoutUrl,
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1),
        });
    }

    public Task<PaymentWebhookResult> ParseAndValidateWebhookAsync(
        PaymentWebhookRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string body = Encoding.UTF8.GetString(request.Body);
        string? signature = request.SignatureHeader;
        if (string.IsNullOrWhiteSpace(signature)
            || !string.Equals(signature, ComputeSignature(body), StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(new PaymentWebhookResult { IsValid = false });
        }

        TestWebhookPayload? payload = JsonSerializer.Deserialize<TestWebhookPayload>(body, JsonOptions);
        if (payload is null || string.IsNullOrWhiteSpace(payload.EventId))
        {
            return Task.FromResult(new PaymentWebhookResult { IsValid = false });
        }

        PaymentEventType eventType = MapEventType(payload.Type);
        Guid? checkoutSessionId = Guid.TryParse(payload.CheckoutSessionId, out Guid cs) ? cs : null;
        Guid? orgSubscriptionId = Guid.TryParse(payload.SubscriptionId, out Guid sub) ? sub : null;

        return Task.FromResult(new PaymentWebhookResult
        {
            IsValid = true,
            ProviderEventId = payload.EventId,
            InternalEventType = eventType,
            CheckoutSessionId = checkoutSessionId,
            OrgSubscriptionId = orgSubscriptionId,
            ProviderSubscriptionReference = payload.SubscriptionId,
            PeriodStart = payload.PeriodStart,
            PeriodEnd = payload.PeriodEnd,
            RawType = payload.Type,
        });
    }

    public Task CancelSubscriptionAsync(
        CancelProviderSubscriptionRequest request,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    private string ComputeSignature(string body)
    {
        byte[] keyBytes = Encoding.UTF8.GetBytes(_options.TestWebhookSecret);
        byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
        byte[] hash = HMACSHA256.HashData(keyBytes, bodyBytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static PaymentEventType MapEventType(string? raw) =>
        raw?.Trim().ToLowerInvariant() switch
        {
            "checkout.completed" => PaymentEventType.CheckoutCompleted,
            "subscription.created" => PaymentEventType.SubscriptionCreated,
            "subscription.updated" => PaymentEventType.SubscriptionUpdated,
            "subscription.canceled" or "subscription.cancelled" => PaymentEventType.SubscriptionCanceled,
            "payment.succeeded" or "invoice.paid" => PaymentEventType.PaymentSucceeded,
            "payment.failed" or "invoice.payment_failed" => PaymentEventType.PaymentFailed,
            _ => PaymentEventType.SubscriptionUpdated,
        };

    private sealed class TestWebhookPayload
    {
        public string? EventId { get; set; }

        public string? Type { get; set; }

        public string? CheckoutSessionId { get; set; }

        public string? SubscriptionId { get; set; }

        public string? OrganizationId { get; set; }

        public DateTimeOffset? PeriodStart { get; set; }

        public DateTimeOffset? PeriodEnd { get; set; }
    }
}
