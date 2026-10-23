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

    /// <summary>The features the product's package can licence (empty when the package publishes no catalogue).</summary>
    public IReadOnlyList<AdminCapabilityOptionDto> CapabilityCatalog { get; init; } = [];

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
