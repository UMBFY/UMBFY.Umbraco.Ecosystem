namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class PaymentWebhookLineItem
{
    public string Description { get; init; } = string.Empty;
    public Guid? ProductId { get; init; }
    public Guid? PlanId { get; init; }
    public int Quantity { get; init; } = 1;
    public long UnitAmountMinor { get; init; }
    public long SubtotalMinor { get; init; }
    public long TaxMinor { get; init; }
    public long DiscountMinor { get; init; }
    public long TotalMinor { get; init; }
    public DateTimeOffset? PeriodStartUtc { get; init; }
    public DateTimeOffset? PeriodEndUtc { get; init; }
}

public sealed class ProviderInvoiceDto
{
    public required string ProviderInvoiceReference { get; init; }
    public string? InvoiceNumber { get; init; }
    public string Status { get; init; } = "open";
    public string Currency { get; init; } = "GBP";
    public long SubtotalMinor { get; init; }
    public long TaxMinor { get; init; }
    public long DiscountMinor { get; init; }
    public long TotalMinor { get; init; }
    public long AmountPaidMinor { get; init; }
    public long AmountDueMinor { get; init; }
    public bool TaxInclusive { get; init; }
    public string? TaxJurisdiction { get; init; }
    public string? HostedInvoiceUrl { get; init; }
    public string? ReceiptUrl { get; init; }
    public string? ProviderSubscriptionReference { get; init; }
    public string? ProviderCustomerReference { get; init; }
    public string? ProviderPaymentReference { get; init; }
    public DateTimeOffset? IssuedUtc { get; init; }
    public DateTimeOffset? DueUtc { get; init; }
    public DateTimeOffset? PaidUtc { get; init; }
    public IReadOnlyList<PaymentWebhookLineItem> Lines { get; init; } = [];
}

public sealed class ProviderRefundRequest
{
    public required string ProviderPaymentReference { get; init; }
    public required long AmountMinor { get; init; }
    public required string Currency { get; init; }
    public string? Reason { get; init; }
    public string? IdempotencyKey { get; init; }

    // Only set for an already persisted, full purchase refund reservation.
    public Guid? PurchaseId { get; init; }
}

public sealed class ProviderRefundResult
{
    public required string ProviderRefundReference { get; init; }
    public string? ProviderPaymentReference { get; init; }
    public required string Status { get; init; }
    public long AmountMinor { get; init; }
    public string Currency { get; init; } = "GBP";
}

public sealed class ProviderPaymentMethodSessionResult
{
    public required string Url { get; init; }
    public DateTimeOffset? ExpiresUtc { get; init; }
}

public sealed class BillingAccountDto
{
    public required Guid OrganizationId { get; init; }
    public string? LegalName { get; init; }
    public string? BillingEmail { get; init; }
    public string? AddressLine1 { get; init; }
    public string? AddressLine2 { get; init; }
    public string? City { get; init; }
    public string? Region { get; init; }
    public string? PostalCode { get; init; }
    public string? CountryCode { get; init; }
    public string? TaxId { get; init; }
    public string? TaxRegistrationType { get; init; }
    public bool TaxExempt { get; init; }
    public string TaxVerificationStatus { get; init; } = "Unverified";
    public DateTimeOffset UpdatedUtc { get; init; }
}

public sealed class UpdateBillingAccountRequest
{
    public string? LegalName { get; init; }
    public string? BillingEmail { get; init; }
    public string? AddressLine1 { get; init; }
    public string? AddressLine2 { get; init; }
    public string? City { get; init; }
    public string? Region { get; init; }
    public string? PostalCode { get; init; }
    public string? CountryCode { get; init; }
    public string? TaxId { get; init; }
    public string? TaxRegistrationType { get; init; }
    public bool? TaxExempt { get; init; }
}

public sealed class PortalBillingOverviewDto
{
    public Guid? SubscriptionId { get; init; }
    public string? SubscriptionStatus { get; init; }
    public string? ProductName { get; init; }
    public string? PlanName { get; init; }
    public DateTimeOffset? NextBillingUtc { get; init; }
    public long? CurrentAmountMinor { get; init; }
    public string? Currency { get; init; }
    public string? PaymentStatus { get; init; }
    public string? BillingEmail { get; init; }
    public string? TaxId { get; init; }
    public string? TaxRegistrationType { get; init; }
    public string? CountryCode { get; init; }
    public DateTimeOffset? CancelsOnUtc { get; init; }
    public string? PendingPlanName { get; init; }
    public DateTimeOffset? PendingChangeEffectiveUtc { get; init; }
    public bool InstallationLimitConflict { get; init; }
    public string? DunningStatus { get; init; }
    public DateTimeOffset? GraceEndsUtc { get; init; }
}

public sealed class PortalInvoiceSummaryDto
{
    public required Guid Id { get; init; }
    public string? InvoiceNumber { get; init; }
    public required string Status { get; init; }
    public required string Currency { get; init; }
    public long TotalMinor { get; init; }
    public DateTimeOffset? IssuedUtc { get; init; }
    public string? HostedInvoiceUrl { get; init; }
    public string? ReceiptUrl { get; init; }
    public string? ProductName { get; init; }
}

public sealed class PortalInvoiceDetailDto
{
    public required Guid Id { get; init; }
    public string? InvoiceNumber { get; init; }
    public required string Status { get; init; }
    public required string Currency { get; init; }
    public long SubtotalMinor { get; init; }
    public long TaxMinor { get; init; }
    public long DiscountMinor { get; init; }
    public long TotalMinor { get; init; }
    public long AmountPaidMinor { get; init; }
    public long AmountDueMinor { get; init; }
    public long AmountRefundedMinor { get; init; }
    public bool TaxInclusive { get; init; }
    public string? TaxJurisdiction { get; init; }
    public DateTimeOffset? IssuedUtc { get; init; }
    public DateTimeOffset? PaidUtc { get; init; }
    public string? HostedInvoiceUrl { get; init; }
    public string? ReceiptUrl { get; init; }
    public IReadOnlyList<PortalInvoiceLineDto> Lines { get; init; } = [];
    public IReadOnlyList<CreditNoteSummaryDto> CreditNotes { get; init; } = [];
}

public sealed class PortalInvoiceLineDto
{
    public required string Description { get; init; }
    public int Quantity { get; init; }
    public long UnitAmountMinor { get; init; }
    public long TaxMinor { get; init; }
    public long TotalMinor { get; init; }
    public DateTimeOffset? PeriodStartUtc { get; init; }
    public DateTimeOffset? PeriodEndUtc { get; init; }
}

public sealed class CreateRefundRequest
{
    public required long AmountMinor { get; init; }
    public required string Reason { get; init; }
}

public sealed class AdminFinanceOverviewDto
{
    public int PastDueInvoiceCount { get; init; }
    public int OpenDunningCount { get; init; }
    public int FailedRefundCount { get; init; }
    public int UnreconciledDriftCount { get; init; }
}

public sealed class AdminInvoiceSummaryDto
{
    public required Guid Id { get; init; }
    public required Guid OrganizationId { get; init; }
    public string? OrganizationName { get; init; }
    public string? InvoiceNumber { get; init; }
    public required string Status { get; init; }
    public required string Currency { get; init; }
    public long TotalMinor { get; init; }
    public long AmountPaidMinor { get; init; }
    public long AmountRefundedMinor { get; init; }
    public DateTimeOffset? IssuedUtc { get; init; }
    public Guid? SubscriptionId { get; init; }
}

public sealed class AdminInvoiceDetailDto
{
    public required AdminInvoiceSummaryDto Invoice { get; init; }
    public IReadOnlyList<PortalInvoiceLineDto> Lines { get; init; } = [];
    public IReadOnlyList<AdminPaymentSummaryDto> Payments { get; init; } = [];
    public IReadOnlyList<AdminRefundSummaryDto> Refunds { get; init; } = [];
    public IReadOnlyList<CreditNoteSummaryDto> CreditNotes { get; init; } = [];
    public string? ProviderInvoiceReference { get; init; }
    public string? HostedInvoiceUrl { get; init; }
    public string? EntitlementStatus { get; init; }
    public long TaxMinor { get; init; }
    public bool TaxInclusive { get; init; }
    public string? TaxJurisdiction { get; init; }
}

public sealed class CreditNoteSummaryDto
{
    public required Guid Id { get; init; }
    public required Guid InvoiceId { get; init; }
    public required Guid OrganizationId { get; init; }
    public required string Status { get; init; }
    public required string Currency { get; init; }
    public long AmountMinor { get; init; }
    public string? Reason { get; init; }
    public string? ProviderCreditNoteReference { get; init; }
    public DateTimeOffset CreatedUtc { get; init; }
}

public sealed class AdminPaymentSummaryDto
{
    public required Guid Id { get; init; }
    public required Guid OrganizationId { get; init; }
    public Guid? InvoiceId { get; init; }
    public required string Status { get; init; }
    public required string Currency { get; init; }
    public long AmountMinor { get; init; }
    public long AmountRefundedMinor { get; init; }
    public long RefundableMinor { get; init; }
    public string? ProviderPaymentReference { get; init; }
    public string? PaymentMethodBrand { get; init; }
    public string? PaymentMethodLast4 { get; init; }
    public DateTimeOffset? PaidUtc { get; init; }
    public string? FailureCategory { get; init; }
}

public sealed class AdminRefundSummaryDto
{
    public required Guid Id { get; init; }
    public required Guid PaymentId { get; init; }
    public Guid? InvoiceId { get; init; }
    public required string Status { get; init; }
    public required string Currency { get; init; }
    public long AmountMinor { get; init; }
    public required string Reason { get; init; }
    public string? ProviderRefundReference { get; init; }
    public DateTimeOffset RequestedUtc { get; init; }
    public DateTimeOffset? CompletedUtc { get; init; }
}

public sealed class AdminDunningSummaryDto
{
    public required Guid Id { get; init; }
    public required Guid OrganizationId { get; init; }
    public string? OrganizationName { get; init; }
    public required Guid SubscriptionId { get; init; }
    public Guid? InvoiceId { get; init; }
    public required string Status { get; init; }
    public int AttemptCount { get; init; }
    public DateTimeOffset FailureStartedUtc { get; init; }
    public DateTimeOffset? GraceEndsUtc { get; init; }
    public string? FailureCategory { get; init; }
    public string? EntitlementStatus { get; init; }
}

public sealed class BillingReconciliationReportDto
{
    public int InspectedInvoices { get; init; }
    public int InspectedPayments { get; init; }
    public int InspectedDunningCases { get; init; }
    public int DriftCount { get; init; }
    public int RepairedCount { get; init; }
    public IReadOnlyList<string> Findings { get; init; } = [];
}
