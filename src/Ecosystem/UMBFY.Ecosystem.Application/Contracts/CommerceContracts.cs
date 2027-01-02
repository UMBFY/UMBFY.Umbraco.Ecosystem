namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class PortalProductDto
{
    public required Guid Id { get; init; }

    public required string Code { get; init; }

    public required string Sku { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public required string Status { get; init; }

    public string? PackageId { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? IconUrl { get; init; }

    public long? FromAmountMinorUnits { get; init; }

    public string? FromCurrency { get; init; }

    public string? FromBillingInterval { get; init; }
}

public sealed class PortalPlanDto
{
    public required Guid Id { get; init; }

    public required Guid ProductId { get; init; }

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

    public IReadOnlyList<PortalPriceDto> Prices { get; init; } = [];

    /// <summary>
    /// For packages that license features per plan: every feature of the package and whether this plan includes it,
    /// in catalogue order. Empty for packages without a feature catalogue.
    /// </summary>
    public IReadOnlyList<PortalPlanCapabilityDto> Capabilities { get; init; } = [];
}

public sealed class PortalPlanCapabilityDto
{
    public required string Key { get; init; }

    public required string Name { get; init; }

    public required string Group { get; init; }

    /// <summary>Always included by the package.</summary>
    public bool Core { get; init; }

    public bool Included { get; init; }
}

public sealed class PortalPriceDto
{
    public required Guid Id { get; init; }

    public required Guid PlanId { get; init; }

    public required Guid ProductId { get; init; }

    public required long AmountMinorUnits { get; init; }

    public required string Currency { get; init; }

    public required string BillingInterval { get; init; }

    public required string Status { get; init; }
}

public sealed class PortalCheckoutRequest
{
    public required Guid OrganizationId { get; init; }

    public required Guid PlanId { get; init; }

    public required Guid PriceId { get; init; }

    public bool StartTrial { get; init; }

    public string? SuccessUrl { get; init; }

    public string? CancelUrl { get; init; }
}

public sealed class PortalCheckoutResultDto
{
    public required Guid CheckoutSessionId { get; init; }

    public required string CheckoutUrl { get; init; }

    public DateTimeOffset? ExpiresUtc { get; init; }

    public bool TrialStarted { get; init; }

    public Guid? SubscriptionId { get; init; }

    public Guid? PurchaseId { get; init; }
}

public sealed class PortalSubscriptionDto
{
    public required Guid Id { get; init; }

    public required Guid OrganizationId { get; init; }

    public required Guid ProductId { get; init; }

    public string? ProductName { get; init; }

    public required Guid PlanId { get; init; }

    public string? PlanName { get; init; }

    public required Guid PriceId { get; init; }

    public required string Status { get; init; }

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
    public required Guid Id { get; init; }

    public required Guid OrganizationId { get; init; }

    public Guid? ProductId { get; init; }

    public string? ProductName { get; init; }

    public Guid? PlanId { get; init; }

    public string? PlanName { get; init; }

    public Guid? OrgSubscriptionId { get; init; }

    public required string SourceType { get; init; }

    public required string FeatureKey { get; init; }

    public int? Quantity { get; init; }

    public int AssignedQuantity { get; init; }

    public DateTimeOffset? ValidFromUtc { get; init; }

    public DateTimeOffset? ValidToUtc { get; init; }

    public required string Status { get; init; }

    public IReadOnlyList<PortalEntitlementAssignmentDto> Assignments { get; init; } = [];
}

public sealed class PortalEntitlementAssignmentDto
{
    public required Guid Id { get; init; }

    public required Guid EntitlementId { get; init; }

    public required Guid InstallationId { get; init; }

    public string? InstallationDisplayName { get; init; }

    public Guid? LicenseId { get; init; }

    public string? LicenseHumanStatus { get; init; }

    public DateTimeOffset AssignedUtc { get; init; }
}

public sealed class PortalCommerceLicenseDto
{
    public required Guid Id { get; init; }

    public required Guid OrganizationId { get; init; }

    public required Guid ProductId { get; init; }

    public string? ProductName { get; init; }

    public string? ProductSku { get; init; }

    public string? PackageId { get; init; }

    public required string Status { get; init; }

    public required string HumanStatus { get; init; }

    public DateTimeOffset? ValidFromUtc { get; init; }

    public DateTimeOffset? ValidToUtc { get; init; }

    public Guid? OrgSubscriptionId { get; init; }

    public Guid? EntitlementId { get; init; }

    public Guid? EntitlementAssignmentId { get; init; }

    public Guid? InstallationId { get; init; }
}

public sealed class InstallationLicenseDto
{
    public required Guid LicenseId { get; init; }

    public required string PackageId { get; init; }

    public required string ProductName { get; init; }

    public string? PlanName { get; init; }

    public required string Status { get; init; }

    public required string HumanStatus { get; init; }

    public DateTimeOffset? ValidFromUtc { get; init; }

    public DateTimeOffset? ValidToUtc { get; init; }

    public string? ManageSubscriptionUrl { get; init; }

    /// <summary>Feature keys the plan includes; null when the plan does not restrict features.</summary>
    public IReadOnlyList<string>? Capabilities { get; init; }

    /// <summary>How many sites the licence covers; null for any number.</summary>
    public int? SiteAllowance { get; init; }

    /// <summary>The plan's lifetime totals per website; a key that is not listed is not limited.</summary>
    public IReadOnlyDictionary<string, int> Limits { get; init; } = new Dictionary<string, int>();
}
