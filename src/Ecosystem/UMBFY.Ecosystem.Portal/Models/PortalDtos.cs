namespace UMBFY.Ecosystem.Portal.Models;

public sealed class AuthResponseDto
{
    public Guid UserId { get; init; }

    public string Email { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string AccessToken { get; init; } = string.Empty;

    public DateTimeOffset ExpiresUtc { get; init; }

    public Guid DefaultOrganizationId { get; init; }

    public string RefreshToken { get; init; } = string.Empty;

    public Guid SessionId { get; init; }
}

public sealed class RegisterResponseDto
{
    public Guid UserId { get; init; }

    public string Email { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public bool VerificationRequired { get; init; }
}

public sealed class PortalUserDto
{
    public Guid Id { get; init; }

    public string Email { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public bool EmailVerified { get; init; }

    public DateTimeOffset? EmailVerifiedUtc { get; init; }

    public DateTimeOffset? PasswordChangedUtc { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? LastLoginUtc { get; init; }
}

public sealed class PortalAuthSessionDto
{
    public Guid Id { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset ExpiresUtc { get; init; }

    public DateTimeOffset? LastSeenUtc { get; init; }

    public string? UserAgent { get; init; }

    public bool IsCurrent { get; init; }
}

public sealed class PortalOrganizationDto
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public string Role { get; init; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; init; }

    public int InstallationCount { get; init; }

    public int MemberCount { get; init; }

    public int ActivePackageCount { get; init; }
}

public sealed class PortalMemberDto
{
    public Guid UserId { get; init; }

    public string Email { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string Role { get; init; } = string.Empty;

    public DateTimeOffset JoinedUtc { get; init; }
}

public sealed class PortalDashboardDto
{
    public Guid OrganizationId { get; init; }

    public string OrganizationName { get; init; } = string.Empty;

    public string HealthStatus { get; init; } = string.Empty;

    public PortalDashboardMetricsDto Metrics { get; init; } = new();

    public IReadOnlyList<PortalAttentionItemDto> AttentionItems { get; init; } = [];

    public IReadOnlyList<PortalInstallationDto> Installations { get; init; } = [];

    public IReadOnlyList<PortalSupportDto> RecentSupport { get; init; } = [];

    public OnboardingStatusDto? Onboarding { get; init; }
}

public sealed class OnboardingStatusDto
{
    public bool EmailVerified { get; init; }

    public bool OrganizationExists { get; init; }

    public bool HasActiveEntitlement { get; init; }

    public bool HasRegisteredInstallation { get; init; }

    public bool HasAssignment { get; init; }

    public bool HasActiveLicense { get; init; }

    public int CompletedCount { get; init; }

    public int TotalCount { get; init; }

    public bool IsComplete { get; init; }

    public IReadOnlyList<OnboardingStepDto> Steps { get; init; } = [];
}

public sealed class OnboardingStepDto
{
    public string Key { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public bool Completed { get; init; }

    public string? Href { get; init; }
}

public sealed class NotificationPreferenceDto
{
    public string Category { get; init; } = string.Empty;

    public bool EmailEnabled { get; init; }

    public bool Mandatory { get; init; }

    public DateTimeOffset? UpdatedUtc { get; init; }
}

public sealed class PortalDashboardMetricsDto
{
    public int InstallationCount { get; init; }

    public int ActiveInstallationCount { get; init; }

    public int ActivePackageCount { get; init; }

    public int LicenseCount { get; init; }

    public string LicenseHealth { get; init; } = "Healthy";

    public int OpenSupportCount { get; init; }

    public int ActiveSubscriptionCount { get; init; }

    public int ActiveLicenseCount { get; init; }

    public int TrialsEndingSoonCount { get; init; }

    public int PaymentAttentionCount { get; init; }
}

public sealed class PortalAttentionItemDto
{
    public string Kind { get; init; } = string.Empty;

    public string Severity { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public Guid? RelatedId { get; init; }
}

public sealed class PortalInstallationDto
{
    public Guid Id { get; init; }

    public Guid InstallationKey { get; init; }

    public string? DisplayName { get; init; }

    public string? Domain { get; init; }

    public string Environment { get; init; } = string.Empty;

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public string Status { get; init; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? LastSeenUtc { get; init; }

    public IReadOnlyList<PortalInstallationPackageDto> Packages { get; init; } = [];
}

public sealed class PortalActivationPendingDto
{
    public Guid InstallationId { get; init; }

    public Guid InstallationKey { get; init; }

    public string? DisplayName { get; init; }

    public string? Domain { get; init; }

    public string? Environment { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public DateTimeOffset ExpiresUtc { get; init; }

    public string Status { get; init; } = string.Empty;
}

public sealed class PortalActivationConfirmResultDto
{
    public Guid InstallationId { get; init; }

    public Guid OrganizationId { get; init; }

    public string Status { get; init; } = string.Empty;
}

public sealed class PortalInstallationPackageDto
{
    public string PackageId { get; init; } = string.Empty;

    public string Version { get; init; } = string.Empty;

    public string? Name { get; init; }

    public string? LicenseHumanStatus { get; init; }
}

public sealed class PortalPackageReleaseDto
{
    public Guid Id { get; init; }

    public string PackageId { get; init; } = string.Empty;

    public string Version { get; init; } = string.Empty;

    public string Channel { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public string SupportStatus { get; init; } = string.Empty;

    public DateTimeOffset? ReleasedUtc { get; init; }

    public string SupportedUmbracoRange { get; init; } = string.Empty;

    public string? MinimumHubVersion { get; init; }

    public string? Summary { get; init; }

    public string? ChangesMarkdown { get; init; }

    public string? FixesMarkdown { get; init; }

    public string? BreakingChangesMarkdown { get; init; }

    public string? UpgradeNotesMarkdown { get; init; }

    public string? ChangelogUrl { get; init; }

    public bool IsSecurityUpdate { get; init; }

    public bool IsCritical { get; init; }

    public bool IsBreakingChange { get; init; }
}

public sealed class PortalPackageUpdateEvaluationDto
{
    public string PackageId { get; init; } = string.Empty;

    public string? PackageName { get; init; }

    public string Status { get; init; } = string.Empty;

    public string? InstalledVersion { get; init; }

    public string? LatestCompatibleVersion { get; init; }

    public string? LatestStableVersion { get; init; }

    public string Channel { get; init; } = "Stable";

    public bool SecurityUpdateAvailable { get; init; }

    public bool CriticalUpdateAvailable { get; init; }

    public bool BreakingChange { get; init; }

    public string Reason { get; init; } = string.Empty;

    public string? ReleaseNotesSummary { get; init; }
}

public sealed class PortalInstallationUpdatesDto
{
    public Guid InstallationId { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public string PreferredChannel { get; init; } = "Stable";

    public IReadOnlyList<PortalPackageUpdateEvaluationDto> Packages { get; init; } = [];

    public DateTimeOffset EvaluatedUtc { get; init; }

    public bool UpdateStatusAvailable { get; init; } = true;
}

public sealed class PortalPackageDto
{
    public string PackageId { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string? LatestStableVersion { get; init; }

    public string? DocumentationUrl { get; init; }

    public string CatalogStatus { get; init; } = string.Empty;

    public bool Installed { get; init; }

    public IReadOnlyList<string> InstalledVersions { get; init; } = [];

    public bool HasLicense { get; init; }

    public string? LicenseHumanStatus { get; init; }
}

public sealed class PortalLicenseDto
{
    public Guid Id { get; init; }

    public Guid ProductId { get; init; }

    public string? ProductName { get; init; }

    public string? ProductSku { get; init; }

    public string Status { get; init; } = string.Empty;

    public string HumanStatus { get; init; } = string.Empty;

    public DateTimeOffset? ValidFromUtc { get; init; }

    public DateTimeOffset? ValidToUtc { get; init; }
}

public sealed class PortalSupportDto
{
    public Guid Id { get; init; }

    public Guid ClientSubmissionId { get; init; }

    public Guid? InstallationId { get; init; }

    public string? PackageId { get; init; }

    public string? PackageVersion { get; init; }

    public string Type { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string? Severity { get; init; }

    public string Status { get; init; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset UpdatedUtc { get; init; }
}

public sealed class CreateSupportRequest
{
    public required string Title { get; init; }

    public required string Description { get; init; }

    public required string Type { get; init; }

    public string? Severity { get; init; }

    public string? PackageId { get; init; }

    public string? PackageVersion { get; init; }

    public Guid? InstallationId { get; init; }
}

public sealed class PortalProductDto
{
    public Guid Id { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Sku { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string Status { get; init; } = string.Empty;

    public string? PackageId { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? IconUrl { get; init; }

    public long? FromAmountMinorUnits { get; init; }

    public string? FromCurrency { get; init; }

    public string? FromBillingInterval { get; init; }
}

public sealed class PortalPlanDto
{
    public Guid Id { get; init; }

    public Guid ProductId { get; init; }

    public string Code { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string BillingType { get; init; } = string.Empty;

    public bool IsFree => string.Equals(BillingType, "Free", StringComparison.Ordinal);

    public bool IsPerpetualPurchase => string.Equals(BillingType, "PerpetualPurchase", StringComparison.Ordinal);

    public bool CanStartTrial => !IsFree && !IsPerpetualPurchase && !RequiresManualProvisioning
        && TrialDays > 0 && Prices.Count > 0;

    // Presentation-only eligibility. The checkout API still verifies the catalogue and payment provider.
    public IReadOnlyList<PortalPriceDto> CheckoutPrices => IsPerpetualPurchase
        ? Prices.Where(p => p.BillingInterval == "None" && p.AmountMinorUnits > 0).ToList()
        : Prices;

    public bool CanCheckout => !RequiresManualProvisioning && CheckoutPrices.Count > 0
        && (!IsPerpetualPurchase || (BillingInterval == "None" && InstallationLimit > 0));

    public string BillingInterval { get; init; } = string.Empty;

    public int TrialDays { get; init; }

    public int InstallationLimit { get; init; }

    public string EntitlementType { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public bool RequiresManualProvisioning { get; init; }

    public IReadOnlyList<string> Features { get; init; } = [];

    public IReadOnlyList<PortalPriceDto> Prices { get; init; } = [];

    /// <summary>Every feature of the package and whether this plan includes it; empty when the package has none.</summary>
    public IReadOnlyList<PortalPlanCapabilityDto> Capabilities { get; init; } = [];
}

public sealed class PortalPlanCapabilityDto
{
    public string Key { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string Group { get; init; } = string.Empty;

    public bool Core { get; init; }

    public bool Included { get; init; }
}

public sealed class PortalPriceDto
{
    public Guid Id { get; init; }

    public Guid PlanId { get; init; }

    public Guid ProductId { get; init; }

    public long AmountMinorUnits { get; init; }

    public string Currency { get; init; } = string.Empty;

    public string BillingInterval { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;
}

public sealed class PortalCheckoutResultDto
{
    public Guid CheckoutSessionId { get; init; }

    public string CheckoutUrl { get; init; } = string.Empty;

    public DateTimeOffset? ExpiresUtc { get; init; }

    public bool TrialStarted { get; init; }

    public Guid? SubscriptionId { get; init; }

    public Guid? PurchaseId { get; init; }
}

public sealed class PortalSubscriptionDto
{
    public Guid Id { get; init; }

    public Guid OrganizationId { get; init; }

    public Guid ProductId { get; init; }

    public string? ProductName { get; init; }

    public Guid PlanId { get; init; }

    public string? PlanName { get; init; }

    public Guid PriceId { get; init; }

    public string Status { get; init; } = string.Empty;

    public DateTimeOffset? CurrentPeriodStartUtc { get; init; }

    public DateTimeOffset? CurrentPeriodEndUtc { get; init; }

    public bool CancelAtPeriodEnd { get; init; }

    public DateTimeOffset? CancelRequestedUtc { get; init; }

    public DateTimeOffset? EffectiveEndUtc { get; init; }

    public DateTimeOffset? CanceledUtc { get; init; }

    public DateTimeOffset? TrialEndsUtc { get; init; }

    public int InstallationLimit { get; init; }

    public int AssignedInstallationCount { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }
}

public sealed class PortalEntitlementDto
{
    public Guid Id { get; init; }

    public Guid OrganizationId { get; init; }

    public Guid? ProductId { get; init; }

    public string? ProductName { get; init; }

    public Guid? PlanId { get; init; }

    public string? PlanName { get; init; }

    public Guid? OrgSubscriptionId { get; init; }

    public string SourceType { get; init; } = string.Empty;

    public string FeatureKey { get; init; } = string.Empty;

    public int? Quantity { get; init; }

    public int AssignedQuantity { get; init; }

    public DateTimeOffset? ValidFromUtc { get; init; }

    public DateTimeOffset? ValidToUtc { get; init; }

    public string Status { get; init; } = string.Empty;

    public IReadOnlyList<PortalEntitlementAssignmentDto> Assignments { get; init; } = [];

    /// <summary>Given automatically, on any number of sites. Never something to assign or manage.</summary>
    public bool IsFreePlan => string.Equals(SourceType, "FreePlan", StringComparison.Ordinal);

    public bool IsPurchase => string.Equals(SourceType, "Purchase", StringComparison.Ordinal);

    public bool IsActive => Status is "Active" or "Grace" or "Trial";

    /// <summary>A bought plan with room for another site.</summary>
    public bool HasFreeCapacity => !IsFreePlan && (Quantity ?? 0) > AssignedQuantity;
}

public sealed class PortalEntitlementAssignmentDto
{
    public Guid Id { get; init; }

    public Guid EntitlementId { get; init; }

    public Guid InstallationId { get; init; }

    public string? InstallationDisplayName { get; init; }

    public Guid? LicenseId { get; init; }

    public string? LicenseHumanStatus { get; init; }

    public DateTimeOffset AssignedUtc { get; init; }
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

public sealed class PortalBillingAccountDto
{
    public Guid OrganizationId { get; init; }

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
}

public sealed class PortalInvoiceSummaryDto
{
    public Guid Id { get; init; }

    public string? InvoiceNumber { get; init; }

    public string Status { get; init; } = string.Empty;

    public string Currency { get; init; } = "GBP";

    public long TotalMinor { get; init; }

    public DateTimeOffset? IssuedUtc { get; init; }

    public string? HostedInvoiceUrl { get; init; }

    public string? ReceiptUrl { get; init; }

    public string? ProductName { get; init; }
}

public sealed class PortalInvoiceDetailDto
{
    public Guid Id { get; init; }

    public string? InvoiceNumber { get; init; }

    public string Status { get; init; } = string.Empty;

    public string Currency { get; init; } = "GBP";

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
    public string Description { get; init; } = string.Empty;

    public int Quantity { get; init; }

    public long UnitAmountMinor { get; init; }

    public long TaxMinor { get; init; }

    public long TotalMinor { get; init; }

    public DateTimeOffset? PeriodStartUtc { get; init; }

    public DateTimeOffset? PeriodEndUtc { get; init; }
}

public sealed class PortalPaymentMethodSessionDto
{
    public string Url { get; init; } = string.Empty;
}

public static class PortalMoneyDisplay
{
    public static string Format(long amountMinor, string currency) => UMBFY.Ecosystem.Ui.UiFormat.Money(amountMinor, currency);

    public static string PriceTerm(string? interval) =>
        interval?.ToLowerInvariant() switch
        {
            "none" => "one-time",
            "monthly" => "/ month",
            "yearly" => "/ year",
            _ => string.Empty,
        };

    public static string IntervalLabel(string? interval) =>
        interval?.ToLowerInvariant() switch
        {
            "monthly" => "month",
            "yearly" => "year",
            _ => interval ?? string.Empty,
        };
}


public sealed class CreditNoteSummaryDto
{
    public Guid Id { get; init; }

    public Guid InvoiceId { get; init; }

    public Guid OrganizationId { get; init; }

    public string Status { get; init; } = string.Empty;

    public string Currency { get; init; } = "GBP";

    public long AmountMinor { get; init; }

    public string? Reason { get; init; }

    public string? ProviderCreditNoteReference { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }
}

/// <summary>A product on the public pricing page (no sign-in). Plans reuse the signed-in plan shape; ids of prices are not published.</summary>
public sealed class PublicPricingProductDto
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string? PackageId { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? IconUrl { get; init; }

    public IReadOnlyList<PortalPlanDto> Plans { get; init; } = [];
}
