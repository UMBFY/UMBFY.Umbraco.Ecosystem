namespace UMBFY.Ecosystem.Application.Contracts;

public enum PaymentEventType
{
    CheckoutCompleted = 0,
    SubscriptionCreated = 1,
    SubscriptionUpdated = 2,
    SubscriptionCanceled = 3,
    PaymentSucceeded = 4,
    PaymentFailed = 5,
    InvoiceCreated = 6,
    InvoiceFinalized = 7,
    InvoicePaid = 8,
    InvoicePaymentFailed = 9,
    InvoiceVoided = 10,
    RefundCreated = 11,
    RefundSucceeded = 12,
    RefundFailed = 13,
    CreditNoteCreated = 14,
    PurchaseCompleted = 15,
    Ignored = 16,
    PurchaseRefundChanged = 17,
}

public sealed class CreateCheckoutSessionRequest
{
    public required Guid OrganizationId { get; init; }

    public required Guid ProductId { get; init; }

    public required Guid PlanId { get; init; }

    public required Guid PriceId { get; init; }

    public required Guid CheckoutSessionId { get; init; }

    public Guid? PurchaseId { get; init; }

    public required string SuccessUrl { get; init; }

    public required string CancelUrl { get; init; }

    public string? CustomerEmail { get; init; }

    public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();
}

public sealed class CheckoutSessionResult
{
    public required string ProviderSessionReference { get; init; }

    public required string CheckoutUrl { get; init; }

    public DateTimeOffset? ExpiresUtc { get; init; }
}

public sealed class PaymentWebhookRequest
{
    public required byte[] Body { get; init; }

    public string? SignatureHeader { get; init; }

    public IReadOnlyDictionary<string, string> Headers { get; init; } = new Dictionary<string, string>();
}

public sealed class PaymentWebhookResult
{
    public bool IsValid { get; init; }

    public string? ProviderEventId { get; init; }

    public PaymentEventType InternalEventType { get; init; }

    public Guid? OrgSubscriptionId { get; init; }

    // Populated by the purchase fulfilment service only after matching a persisted checkout.
    public Guid? VerifiedPurchaseId { get; init; }

    public Guid? CheckoutSessionId { get; init; }

    public string? ProviderCheckoutSessionReference { get; init; }

    // Sandbox checkout evidence obtained from the provider, then matched to persisted purchase facts.
    public Guid? ProviderPurchaseId { get; init; }

    public Guid? ProviderProductId { get; init; }

    public Guid? ProviderPlanId { get; init; }

    public Guid? ProviderPriceId { get; init; }

    public string? ProviderPriceReference { get; init; }

    public Guid? OrganizationId { get; init; }

    public string? ProviderSubscriptionReference { get; init; }

    public string? ProviderCustomerReference { get; init; }

    public string? ProviderInvoiceReference { get; init; }

    public string? ProviderPaymentReference { get; init; }

    public string? ProviderRefundReference { get; init; }

    public Guid? ProviderRefundReservationId { get; init; }

    public string? ProviderRefundStatus { get; init; }

    public string? ProviderCreditNoteReference { get; init; }

    public string? InvoiceNumber { get; init; }

    public string? Currency { get; init; }

    public long? SubtotalMinor { get; init; }

    public long? TaxMinor { get; init; }

    public long? DiscountMinor { get; init; }

    public long? TotalMinor { get; init; }

    public long? AmountPaidMinor { get; init; }

    public bool? TaxInclusive { get; init; }

    public string? TaxJurisdiction { get; init; }

    public string? HostedInvoiceUrl { get; init; }

    public string? ReceiptUrl { get; init; }

    public string? FailureCategory { get; init; }

    public string? PaymentMethodBrand { get; init; }

    public string? PaymentMethodLast4 { get; init; }

    public IReadOnlyList<PaymentWebhookLineItem> LineItems { get; init; } = [];

    public DateTimeOffset? PeriodStart { get; init; }

    public DateTimeOffset? PeriodEnd { get; init; }

    public string? RawType { get; init; }
}

public sealed class CancelProviderSubscriptionRequest
{
    public required string ProviderSubscriptionReference { get; init; }

    public bool CancelAtPeriodEnd { get; init; } = true;
}
