namespace UMBFY.Ecosystem.Application.Contracts;

public enum PaymentEventType
{
    CheckoutCompleted = 0,
    SubscriptionCreated = 1,
    SubscriptionUpdated = 2,
    SubscriptionCanceled = 3,
    PaymentSucceeded = 4,
    PaymentFailed = 5,
}

public sealed class CreateCheckoutSessionRequest
{
    public required Guid OrganizationId { get; init; }

    public required Guid ProductId { get; init; }

    public required Guid PlanId { get; init; }

    public required Guid PriceId { get; init; }

    public required Guid CheckoutSessionId { get; init; }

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

    public Guid? CheckoutSessionId { get; init; }

    public string? ProviderSubscriptionReference { get; init; }

    public string? ProviderCustomerReference { get; init; }

    public DateTimeOffset? PeriodStart { get; init; }

    public DateTimeOffset? PeriodEnd { get; init; }

    public string? RawType { get; init; }
}

public sealed class CancelProviderSubscriptionRequest
{
    public required string ProviderSubscriptionReference { get; init; }

    public bool CancelAtPeriodEnd { get; init; } = true;
}
