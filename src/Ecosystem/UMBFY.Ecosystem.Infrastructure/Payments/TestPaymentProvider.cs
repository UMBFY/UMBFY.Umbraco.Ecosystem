using System.Collections.Concurrent;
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

    private static readonly ConcurrentDictionary<string, ProviderInvoiceDto> Invoices = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, ProviderRefundResult> Refunds = new(StringComparer.Ordinal);

    private readonly EcosystemCommerceOptions _options;
    private readonly ConcurrentQueue<ProviderRefundRequest> _refundCalls = new();

    public TestPaymentProvider(IOptions<EcosystemCommerceOptions> options)
    {
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    public string ProviderName => "Test";

    /// <summary>Captured CreateRefundAsync invocations for this provider instance (tests).</summary>
    public IReadOnlyList<ProviderRefundRequest> RefundCalls => _refundCalls.ToArray();

    public int RefundCallCount => _refundCalls.Count;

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
        Guid? organizationId = Guid.TryParse(payload.OrganizationId, out Guid org) ? org : null;

        IReadOnlyList<PaymentWebhookLineItem> lines = payload.Lines is { Count: > 0 }
            ? payload.Lines.Select(line => new PaymentWebhookLineItem
            {
                Description = line.Description ?? "Line",
                ProductId = Guid.TryParse(line.ProductId, out Guid productId) ? productId : null,
                PlanId = Guid.TryParse(line.PlanId, out Guid planId) ? planId : null,
                Quantity = line.Quantity <= 0 ? 1 : line.Quantity,
                UnitAmountMinor = line.UnitAmountMinor,
                SubtotalMinor = line.SubtotalMinor,
                TaxMinor = line.TaxMinor,
                DiscountMinor = line.DiscountMinor,
                TotalMinor = line.TotalMinor,
                PeriodStartUtc = line.PeriodStartUtc,
                PeriodEndUtc = line.PeriodEndUtc,
            }).ToList()
            : [];

        if (!string.IsNullOrWhiteSpace(payload.ProviderInvoiceReference))
        {
            var invoice = new ProviderInvoiceDto
            {
                ProviderInvoiceReference = payload.ProviderInvoiceReference,
                InvoiceNumber = payload.InvoiceNumber,
                Status = MapProviderInvoiceStatus(eventType),
                Currency = payload.Currency ?? "GBP",
                SubtotalMinor = payload.SubtotalMinor ?? 0,
                TaxMinor = payload.TaxMinor ?? 0,
                DiscountMinor = payload.DiscountMinor ?? 0,
                TotalMinor = payload.TotalMinor ?? 0,
                AmountPaidMinor = payload.AmountPaidMinor ?? 0,
                AmountDueMinor = Math.Max(
                    0,
                    (payload.TotalMinor ?? 0) - (payload.AmountPaidMinor ?? 0)),
                TaxInclusive = payload.TaxInclusive ?? false,
                TaxJurisdiction = payload.TaxJurisdiction,
                HostedInvoiceUrl = payload.HostedInvoiceUrl,
                ReceiptUrl = payload.ReceiptUrl,
                ProviderSubscriptionReference = payload.ProviderSubscriptionReference ?? payload.SubscriptionId,
                ProviderCustomerReference = payload.ProviderCustomerReference,
                ProviderPaymentReference = payload.ProviderPaymentReference,
                IssuedUtc = payload.PeriodStart,
                Lines = lines,
            };
            Invoices[payload.ProviderInvoiceReference] = invoice;
        }

        return Task.FromResult(new PaymentWebhookResult
        {
            IsValid = true,
            ProviderEventId = payload.EventId,
            InternalEventType = eventType,
            CheckoutSessionId = checkoutSessionId,
            ProviderCheckoutSessionReference = payload.ProviderCheckoutSessionReference,
            OrgSubscriptionId = orgSubscriptionId,
            OrganizationId = organizationId,
            ProviderSubscriptionReference = payload.ProviderSubscriptionReference ?? payload.SubscriptionId,
            ProviderCustomerReference = payload.ProviderCustomerReference,
            ProviderInvoiceReference = payload.ProviderInvoiceReference,
            ProviderPaymentReference = payload.ProviderPaymentReference,
            ProviderRefundReference = payload.ProviderRefundReference,
            ProviderCreditNoteReference = payload.ProviderCreditNoteReference,
            InvoiceNumber = payload.InvoiceNumber,
            Currency = payload.Currency,
            SubtotalMinor = payload.SubtotalMinor,
            TaxMinor = payload.TaxMinor,
            DiscountMinor = payload.DiscountMinor,
            TotalMinor = payload.TotalMinor,
            AmountPaidMinor = payload.AmountPaidMinor,
            TaxInclusive = payload.TaxInclusive,
            TaxJurisdiction = payload.TaxJurisdiction,
            HostedInvoiceUrl = payload.HostedInvoiceUrl,
            ReceiptUrl = payload.ReceiptUrl,
            FailureCategory = payload.FailureCategory,
            PaymentMethodBrand = payload.PaymentMethodBrand,
            PaymentMethodLast4 = payload.PaymentMethodLast4,
            LineItems = lines,
            PeriodStart = payload.PeriodStart,
            PeriodEnd = payload.PeriodEnd,
            RawType = payload.Type,
        });
    }

    public Task CancelSubscriptionAsync(
        CancelProviderSubscriptionRequest request,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<ProviderInvoiceDto?> GetInvoiceAsync(
        string providerInvoiceReference,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerInvoiceReference))
        {
            return Task.FromResult<ProviderInvoiceDto?>(null);
        }

        return Task.FromResult(
            Invoices.TryGetValue(providerInvoiceReference, out ProviderInvoiceDto? invoice)
                ? invoice
                : null);
    }

    public Task<IReadOnlyList<ProviderInvoiceDto>> ListInvoicesAsync(
        string? providerCustomerReference,
        int take,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take <= 0 ? 50 : take, 1, 200);
        IEnumerable<ProviderInvoiceDto> query = Invoices.Values;
        if (!string.IsNullOrWhiteSpace(providerCustomerReference))
        {
            query = query.Where(x =>
                string.Equals(
                    x.ProviderCustomerReference,
                    providerCustomerReference,
                    StringComparison.Ordinal));
        }

        return Task.FromResult<IReadOnlyList<ProviderInvoiceDto>>(query.Take(take).ToList());
    }

    public Task<ProviderRefundResult> CreateRefundAsync(
        ProviderRefundRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        _refundCalls.Enqueue(request);

        string refundRef = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? $"re_{Guid.NewGuid():N}"
            : $"re_{request.IdempotencyKey}";

        ProviderRefundResult result = Refunds.GetOrAdd(
            refundRef,
            _ => new ProviderRefundResult
            {
                ProviderRefundReference = refundRef,
                ProviderPaymentReference = request.ProviderPaymentReference,
                Status = "succeeded",
                AmountMinor = request.AmountMinor,
                Currency = request.Currency,
            });

        return Task.FromResult(result);
    }

    public Task<ProviderPaymentMethodSessionResult> CreatePaymentMethodUpdateSessionAsync(
        string providerCustomerReference,
        string returnUrl,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerCustomerReference))
        {
            throw new ArgumentException("Customer reference is required.", nameof(providerCustomerReference));
        }

        if (string.IsNullOrWhiteSpace(returnUrl) || !Uri.TryCreate(returnUrl, UriKind.Absolute, out _))
        {
            throw new ArgumentException("A valid absolute returnUrl is required.", nameof(returnUrl));
        }

        return Task.FromResult(new ProviderPaymentMethodSessionResult
        {
            Url = $"https://pay.stripe.com/test/setup/{Uri.EscapeDataString(providerCustomerReference)}",
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(1),
        });
    }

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
            "purchase.completed" => PaymentEventType.PurchaseCompleted,
            "subscription.created" => PaymentEventType.SubscriptionCreated,
            "subscription.updated" => PaymentEventType.SubscriptionUpdated,
            "subscription.canceled" or "subscription.cancelled" => PaymentEventType.SubscriptionCanceled,
            "payment.succeeded" => PaymentEventType.PaymentSucceeded,
            "payment.failed" => PaymentEventType.PaymentFailed,
            "invoice.created" => PaymentEventType.InvoiceCreated,
            "invoice.finalized" => PaymentEventType.InvoiceFinalized,
            "invoice.paid" => PaymentEventType.InvoicePaid,
            "invoice.payment_failed" => PaymentEventType.InvoicePaymentFailed,
            "invoice.voided" => PaymentEventType.InvoiceVoided,
            "refund.created" => PaymentEventType.RefundCreated,
            "refund.succeeded" => PaymentEventType.RefundSucceeded,
            "refund.failed" => PaymentEventType.RefundFailed,
            "credit_note.created" => PaymentEventType.CreditNoteCreated,
            _ => PaymentEventType.SubscriptionUpdated,
        };

    private static string MapProviderInvoiceStatus(PaymentEventType eventType) =>
        eventType switch
        {
            PaymentEventType.InvoicePaid or PaymentEventType.PaymentSucceeded or PaymentEventType.PurchaseCompleted => "paid",
            PaymentEventType.InvoicePaymentFailed or PaymentEventType.PaymentFailed => "open",
            PaymentEventType.InvoiceVoided => "void",
            PaymentEventType.InvoiceFinalized => "open",
            PaymentEventType.InvoiceCreated => "draft",
            _ => "open",
        };

    private sealed class TestWebhookPayload
    {
        public string? EventId { get; set; }

        public string? Type { get; set; }

        public string? CheckoutSessionId { get; set; }

        public string? ProviderCheckoutSessionReference { get; set; }

        public string? SubscriptionId { get; set; }

        public string? OrganizationId { get; set; }

        public string? ProviderSubscriptionReference { get; set; }

        public string? ProviderCustomerReference { get; set; }

        public string? ProviderInvoiceReference { get; set; }

        public string? ProviderPaymentReference { get; set; }

        public string? ProviderRefundReference { get; set; }

        public string? ProviderCreditNoteReference { get; set; }

        public string? InvoiceNumber { get; set; }

        public string? Currency { get; set; }

        public long? SubtotalMinor { get; set; }

        public long? TaxMinor { get; set; }

        public long? DiscountMinor { get; set; }

        public long? TotalMinor { get; set; }

        public long? AmountPaidMinor { get; set; }

        public bool? TaxInclusive { get; set; }

        public string? TaxJurisdiction { get; set; }

        public string? HostedInvoiceUrl { get; set; }

        public string? ReceiptUrl { get; set; }

        public string? FailureCategory { get; set; }

        public string? PaymentMethodBrand { get; set; }

        public string? PaymentMethodLast4 { get; set; }

        public DateTimeOffset? PeriodStart { get; set; }

        public DateTimeOffset? PeriodEnd { get; set; }

        public List<TestWebhookLine>? Lines { get; set; }
    }

    private sealed class TestWebhookLine
    {
        public string? Description { get; set; }

        public string? ProductId { get; set; }

        public string? PlanId { get; set; }

        public int Quantity { get; set; } = 1;

        public long UnitAmountMinor { get; set; }

        public long SubtotalMinor { get; set; }

        public long TaxMinor { get; set; }

        public long DiscountMinor { get; set; }

        public long TotalMinor { get; set; }

        public DateTimeOffset? PeriodStartUtc { get; set; }

        public DateTimeOffset? PeriodEndUtc { get; set; }
    }
}
