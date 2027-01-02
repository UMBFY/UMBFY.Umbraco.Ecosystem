namespace UMBFY.Ecosystem.Application.Contracts;

/// <summary>Persisted purchase state, not a payment-provider acknowledgement.</summary>
public sealed class PurchaseOverviewDto
{
    public Guid Id { get; init; }
    public Guid OrganizationId { get; init; }
    public string OrganizationName { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public string PlanName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset CreatedUtc { get; init; }
    public DateTimeOffset? PurchasedUtc { get; init; }
}

public sealed class PurchasePageDto
{
    public IReadOnlyList<PurchaseOverviewDto> Items { get; init; } = [];
    public bool HasMore { get; init; }
}

public sealed class PurchaseDetailDto
{
    public required PurchaseOverviewDto Purchase { get; init; }
    public string CheckoutStatus { get; init; } = "Unknown";
    public DateTimeOffset? CheckoutExpiresUtc { get; init; }
    public string PaymentVerification { get; init; } = "NotRecorded";
    public Guid? InvoiceId { get; init; }
    public string? Currency { get; init; }
    public long? PaidMinor { get; init; }
    public long? RefundedMinor { get; init; }
    public Guid? EntitlementId { get; init; }
    public string? EntitlementStatus { get; init; }
    public IReadOnlyList<PurchaseLicenseDto> Licenses { get; init; } = [];
    public bool HasMoreLicenses { get; init; }
    public IReadOnlyList<PurchaseRefundHistoryDto> Refunds { get; init; } = [];
    public bool HasMoreRefunds { get; init; }
}

public sealed class PurchaseLicenseDto
{
    public Guid Id { get; init; }
    public Guid? InstallationId { get; init; }
    public string? InstallationName { get; init; }
    public string Status { get; init; } = string.Empty;
}

public sealed class PurchaseRefundHistoryDto
{
    public string Status { get; init; } = string.Empty;
    public long AmountMinor { get; init; }
    public string Currency { get; init; } = string.Empty;
    public DateTimeOffset RequestedUtc { get; init; }
    public DateTimeOffset? CompletedUtc { get; init; }
}

/// <summary>Operator-only refund target, resolved from verified purchase ledger rather than submitted by the browser.</summary>
public sealed class AdminPurchaseDetailDto
{
    public required PurchaseDetailDto Detail { get; init; }
    public Guid? RefundPaymentId { get; init; }
    public long? FullRefundAmountMinor { get; init; }
    public bool CanRequestFullRefund => RefundPaymentId is not null && FullRefundAmountMinor > 0;
}
