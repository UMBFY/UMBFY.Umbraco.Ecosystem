namespace UMBFY.Ecosystem.Portal.Models;

public sealed class PortalPurchaseOverviewDto
{
    public Guid Id { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public string PlanName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset CreatedUtc { get; init; }
    public DateTimeOffset? PurchasedUtc { get; init; }
}

public sealed class PortalPurchasePageDto
{
    public IReadOnlyList<PortalPurchaseOverviewDto> Items { get; init; } = [];
    public bool HasMore { get; init; }
}

public sealed class PortalPurchaseDetailDto
{
    public PortalPurchaseOverviewDto Purchase { get; init; } = new();
    public string CheckoutStatus { get; init; } = "Unknown";
    public DateTimeOffset? CheckoutExpiresUtc { get; init; }
    public string PaymentVerification { get; init; } = "NotRecorded";
    public Guid? InvoiceId { get; init; }
    public string? Currency { get; init; }
    public long? PaidMinor { get; init; }
    public long? RefundedMinor { get; init; }
    public Guid? EntitlementId { get; init; }
    public string? EntitlementStatus { get; init; }
    public IReadOnlyList<PortalPurchaseLicenseDto> Licenses { get; init; } = [];
    public bool HasMoreLicenses { get; init; }
    public IReadOnlyList<PortalPurchaseRefundDto> Refunds { get; init; } = [];
    public bool HasMoreRefunds { get; init; }
}

public sealed class PortalPurchaseLicenseDto
{
    public Guid Id { get; init; }
    public Guid? InstallationId { get; init; }
    public string? InstallationName { get; init; }
    public string Status { get; init; } = string.Empty;
}

public sealed class PortalPurchaseRefundDto
{
    public string Status { get; init; } = string.Empty;
    public long AmountMinor { get; init; }
    public string Currency { get; init; } = string.Empty;
    public DateTimeOffset RequestedUtc { get; init; }
    public DateTimeOffset? CompletedUtc { get; init; }
}
