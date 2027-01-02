namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class AdminProductDetailDto
{
    public Guid Id { get; init; }

    public required string Name { get; init; }

    public required string Code { get; init; }

    public required string Sku { get; init; }

    public string? Description { get; init; }

    public string? PackageId { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? IconUrl { get; init; }

    public required string Status { get; init; }

    public int SortOrder { get; init; }

    public int PlanCount { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset UpdatedUtc { get; init; }

    public IReadOnlyList<AdminPlanSummaryDto> Plans { get; init; } = [];
}

public sealed class AdminPlanSummaryDto
{
    public Guid Id { get; init; }

    public Guid ProductId { get; init; }

    public required string Code { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public required string BillingType { get; init; }

    public required string BillingInterval { get; init; }

    public int TrialDays { get; init; }

    public int InstallationLimit { get; init; }

    public required string EntitlementType { get; init; }

    public required string Status { get; init; }

    public bool RequiresManualProvisioning { get; init; }

    public IReadOnlyList<string> Features { get; init; } = [];

    public int PriceCount { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset UpdatedUtc { get; init; }
}

public sealed class AdminPlanDetailDto
{
    public Guid Id { get; init; }

    public Guid ProductId { get; init; }

    public string? ProductName { get; init; }

    public required string Code { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public required string BillingType { get; init; }

    public required string BillingInterval { get; init; }

    public int TrialDays { get; init; }

    public int InstallationLimit { get; init; }

    public required string EntitlementType { get; init; }

    public required string Status { get; init; }

    public bool RequiresManualProvisioning { get; init; }

    public IReadOnlyList<string> Features { get; init; } = [];

    /// <summary>Feature keys the plan includes, or null when it licenses the whole package.</summary>
    public IReadOnlyList<string>? Capabilities { get; init; }

    /// <summary>Whether the package requires explicit paid feature keys; a null list is not an unrestricted grant.</summary>
    public bool RequiresExplicitCapabilities { get; init; }

    /// <summary>The features the product's package can licence (empty when the package publishes no catalogue).</summary>
    public IReadOnlyList<AdminCapabilityOptionDto> CapabilityCatalog { get; init; } = [];

    /// <summary>Lifetime totals per website; anything not listed is not limited.</summary>
    public IReadOnlyList<AdminPlanAllowanceDto> Allowances { get; init; } = [];

    public IReadOnlyList<AdminPriceSummaryDto> Prices { get; init; } = [];

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset UpdatedUtc { get; init; }
}

public sealed class AdminPriceSummaryDto
{
    public Guid Id { get; init; }

    public Guid PlanId { get; init; }

    public Guid ProductId { get; init; }

    public required string Currency { get; init; }

    public long AmountMinor { get; init; }

    public required string BillingInterval { get; init; }

    public required string Status { get; init; }

    public DateTimeOffset EffectiveFromUtc { get; init; }

    public DateTimeOffset? EffectiveUntilUtc { get; init; }

    public string? ProviderPriceReference { get; init; }

    public required string SyncStatus { get; init; }

    public string? SyncError { get; init; }

    public DateTimeOffset? LastSyncedUtc { get; init; }

    public string? ProviderMode { get; init; }
}

public sealed class CreateAdminProductRequest
{
    public required string Name { get; init; }

    public required string Code { get; init; }

    public required string Sku { get; init; }

    public string? Description { get; init; }

    public string? PackageId { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? IconUrl { get; init; }

    public int SortOrder { get; init; }
}

public sealed class UpdateAdminProductRequest
{
    public required string Name { get; init; }

    public string? Description { get; init; }

    public string? PackageId { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? IconUrl { get; init; }

    public int SortOrder { get; init; }
}

public sealed class CreateAdminPlanRequest
{
    public required string Name { get; init; }

    public required string Code { get; init; }

    public string? Description { get; init; }

    public required string BillingType { get; init; }

    public string? BillingInterval { get; init; }

    public int TrialDays { get; init; }

    public int InstallationLimit { get; init; }

    public required string EntitlementType { get; init; }

    public bool RequiresManualProvisioning { get; init; }

    public IReadOnlyList<string>? Features { get; init; }
}

public sealed class UpdateAdminPlanRequest
{
    public required string Name { get; init; }

    public string? Description { get; init; }

    public int TrialDays { get; init; }

    public int InstallationLimit { get; init; }

    public required string EntitlementType { get; init; }

    public bool RequiresManualProvisioning { get; init; }

    public IReadOnlyList<string>? Features { get; init; }
}

/// <summary>Which features a plan includes.</summary>
public sealed class UpdateAdminPlanCapabilitiesRequest
{
    /// <summary>False: the plan licenses the whole package. True: only <see cref="Capabilities"/>.</summary>
    public bool Restrict { get; init; }

    public IReadOnlyList<string>? Capabilities { get; init; }
}

/// <summary>A feature a package can licence, as shown in the plan editor.</summary>
public sealed class AdminCapabilityOptionDto
{
    public required string Key { get; init; }

    public required string Name { get; init; }

    public required string Group { get; init; }

    /// <summary>Always included by the package; shown ticked and cannot be removed.</summary>
    public bool Core { get; init; }

    /// <summary>Other features this one uses (a starter kit's blocks and looks), so a plan can include them too.</summary>
    public IReadOnlyList<string> Requires { get; init; } = [];
}

public sealed class CreateAdminPriceRequest
{
    public required string Currency { get; init; }

    public long AmountMinor { get; init; }

    public required string BillingInterval { get; init; }

    public DateTimeOffset? EffectiveFromUtc { get; init; }

    public DateTimeOffset? EffectiveUntilUtc { get; init; }
}

public sealed class AdminPaymentProviderStatusDto
{
    public required string Provider { get; init; }

    public required string Mode { get; init; }

    public required string Status { get; init; }

    public bool SecretKeyConfigured { get; init; }

    public bool WebhookSecretConfigured { get; init; }

    public bool PublishableKeyConfigured { get; init; }

    public string? WebhookEndpoint { get; init; }

    public DateTimeOffset? LastWebhookUtc { get; init; }

    public DateTimeOffset? LastSuccessfulWebhookUtc { get; init; }

    public int RecentFailureCount { get; init; }

    public string? ConfigurationIssue { get; init; }
}

public sealed class AdminPaymentProviderTestResultDto
{
    public required string Provider { get; init; }

    public required string Result { get; init; }

    public string? Detail { get; init; }
}

public sealed class AdminPaymentEventDto
{
    public DateTimeOffset TimeUtc { get; init; }

    public required string Type { get; init; }

    public required string Provider { get; init; }

    public required string Status { get; init; }

    public Guid? RelatedSubscriptionId { get; init; }

    public string? CorrelationId { get; init; }
}

/// <summary>
/// An operator granting an organization an entitlement directly, without a payment provider.
/// </summary>
/// <remarks>
/// Completes the path <c>EntitlementSourceType.ManualGrant</c> was defined for: selling by invoice,
/// comping a partner, extending a trial by hand, or licensing an internal site. Checkout always
/// resolves a payment provider, so without this an organization cannot hold an entitlement unless
/// Stripe is live.
/// </remarks>
public sealed class AdminGrantEntitlementRequest
{
    public Guid OrganizationId { get; init; }

    public Guid PlanId { get; init; }

    /// <summary>When the entitlement stops being valid. Null grants it open-ended.</summary>
    public DateTimeOffset? ValidUntilUtc { get; init; }

    /// <summary>Why it was granted. Recorded in the audit entry; operators should say which deal or ticket.</summary>
    public string? Reason { get; init; }
}

public sealed class AdminGrantedEntitlementDto
{
    public required Guid EntitlementId { get; init; }

    public required Guid OrganizationId { get; init; }

    public required Guid ProductId { get; init; }

    public required Guid PlanId { get; init; }

    public required string ProductName { get; init; }

    public required string PlanName { get; init; }

    public required string Status { get; init; }

    public DateTimeOffset ValidFromUtc { get; init; }

    public DateTimeOffset? ValidUntilUtc { get; init; }

    public int InstallationLimit { get; init; }
}

/// <summary>
/// Everything needed to put one sellable thing on the shelf, in one request.
/// </summary>
/// <remarks>
/// The step-by-step screens mirror the data model: a product, then a plan, then a price, each with
/// its own activation, and each refusing to activate until the one before it has. An operator who
/// does not already know those rules has to discover them from error messages, and the usual dead
/// end is a priced plan whose price will not publish because no payment provider is configured —
/// which is not in fact required to license anything. This asks for the few facts that cannot be
/// derived and applies the rules itself.
/// </remarks>
public sealed class AdminQuickSetupProductRequest
{
    /// <summary>Shown to customers, e.g. "UMBFY Starter Kit". Code and SKU are derived from it.</summary>
    public required string ProductName { get; init; }

    /// <summary>The NuGet package id the Hub reports, e.g. "UMBFY.Umbraco.StarterKit".</summary>
    public string? PackageId { get; init; }

    public string? Description { get; init; }

    /// <summary>Shown to customers, e.g. "Pro". The plan code is derived from it.</summary>
    public required string PlanName { get; init; }

    /// <summary>How many installations one purchase covers.</summary>
    public int InstallationLimit { get; init; } = 1;

    /// <summary>
    /// False: priced for self-serve checkout, so <see cref="AmountMinor"/> applies. True: no price at
    /// all — the plan is invoiced or internal, reaches a customer through an operator grant, and the
    /// portal offers contact rather than checkout.
    /// </summary>
    public bool InvoicedOrInternal { get; init; }

    /// <summary>Minor units (pence, cents). Ignored when <see cref="InvoicedOrInternal"/>.</summary>
    public long AmountMinor { get; init; }

    public string? Currency { get; init; }

    /// <summary>Monthly, Yearly, or None for a one-off purchase.</summary>
    public string? BillingInterval { get; init; }

    /// <summary>Days of free trial, zero for none.</summary>
    public int TrialDays { get; init; }

    /// <summary>
    /// Null or empty licenses the whole package for legacy unrestricted packages. Inqivo Pro requires
    /// all paid feature keys explicitly. A non-empty list restricts the plan to the listed catalogue keys.
    /// </summary>
    public IReadOnlyList<string>? Capabilities { get; init; }
}

/// <summary>What a quick setup produced, and what is left to do.</summary>
public sealed class AdminQuickSetupResultDto
{
    public required Guid ProductId { get; init; }

    public required Guid PlanId { get; init; }

    /// <summary>Null for an invoiced or internal plan, which has no price.</summary>
    public Guid? PriceId { get; init; }

    public required string ProductName { get; init; }

    public required string PlanName { get; init; }

    public required int InstallationLimit { get; init; }

    /// <summary>True when the plan can be granted to an organization right now.</summary>
    public required bool ReadyToGrant { get; init; }

    /// <summary>
    /// True when the price still has to be published to a payment provider before a customer can
    /// check out. Granting does not wait for this.
    /// </summary>
    public required bool NeedsPricePublishedToSellOnline { get; init; }
}

/// <summary>A plan a bundle includes.</summary>
public sealed class AdminBundleItemDto
{
    public required Guid PlanId { get; init; }

    public required string ProductName { get; init; }

    public required string PlanName { get; init; }

    public string? PackageId { get; init; }

    public required string PlanStatus { get; init; }

    public required string ProductStatus { get; init; }

    /// <summary>False when the plan or its product is not Active, so the bundle would not deliver it.</summary>
    public required bool Deliverable { get; init; }
}

/// <summary>A plan that could join a bundle, and why it may not.</summary>
public sealed class AdminBundleCandidateDto
{
    public required Guid PlanId { get; init; }

    public required string ProductName { get; init; }

    public required string PlanName { get; init; }

    public string? PackageId { get; init; }

    /// <summary>Null when it can be added; otherwise what stops it.</summary>
    public string? UnavailableReason { get; init; }
}

/// <summary>What a plan includes, and what else it could.</summary>
public sealed class AdminPlanBundleDto
{
    public required IReadOnlyList<AdminBundleItemDto> Contents { get; init; }

    public required IReadOnlyList<AdminBundleCandidateDto> Candidates { get; init; }
}

public sealed class AdminBundleItemRequest
{
    public required Guid IncludedPlanId { get; init; }
}

/// <summary>A package the platform knows about, from the feed or added by hand.</summary>
public sealed class AdminCatalogPackageDto
{
    /// <summary>The NuGet id, which is exactly what an installation reports about itself.</summary>
    public required string PackageId { get; init; }

    public required string Name { get; init; }

    public string? LatestStableVersion { get; init; }

    /// <summary>True when a product already licenses this package.</summary>
    public required bool HasProduct { get; init; }
}

/// <summary>What a catalogue sync did.</summary>
public sealed class AdminPackageSyncResultDto
{
    public required int Discovered { get; init; }

    public required int PackagesAdded { get; init; }

    public required int PackagesUpdated { get; init; }

    public required int DraftProductsCreated { get; init; }

    public required int Skipped { get; init; }
}
