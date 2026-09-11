namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class PortalProductDto
{
    public required Guid Id { get; init; }

    public required string Sku { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public required string Status { get; init; }
}

public sealed class PortalPlanDto
{
    public required Guid Id { get; init; }

    public required Guid ProductId { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public required string BillingInterval { get; init; }

    public required string Status { get; init; }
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

public sealed class PortalCheckoutResultDto
{
    public required Guid CheckoutSessionId { get; init; }

    public required string CheckoutUrl { get; init; }

    public DateTimeOffset? ExpiresUtc { get; init; }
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

    public DateTimeOffset? CanceledUtc { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }
}

public sealed class PortalEntitlementDto
{
    public required Guid Id { get; init; }

    public required Guid OrganizationId { get; init; }

    public Guid? ProductId { get; init; }

    public string? ProductName { get; init; }

    public Guid? OrgSubscriptionId { get; init; }

    public required string FeatureKey { get; init; }

    public int? Quantity { get; init; }

    public int AssignedQuantity { get; init; }

    public DateTimeOffset? ValidFromUtc { get; init; }

    public DateTimeOffset? ValidToUtc { get; init; }

    public required string Status { get; init; }
}

public sealed class PortalEntitlementAssignmentDto
{
    public required Guid Id { get; init; }

    public required Guid EntitlementId { get; init; }

    public required Guid InstallationId { get; init; }

    public string? InstallationDisplayName { get; init; }

    public Guid? LicenseId { get; init; }

    public DateTimeOffset AssignedUtc { get; init; }
}

public sealed class PortalCommerceLicenseDto
{
    public required Guid Id { get; init; }

    public required Guid OrganizationId { get; init; }

    public required Guid ProductId { get; init; }

    public string? ProductName { get; init; }

    public string? ProductSku { get; init; }

    public required string Status { get; init; }

    public required string HumanStatus { get; init; }

    public DateTimeOffset? ValidFromUtc { get; init; }

    public DateTimeOffset? ValidToUtc { get; init; }

    public Guid? OrgSubscriptionId { get; init; }

    public Guid? EntitlementId { get; init; }

    public Guid? EntitlementAssignmentId { get; init; }

    public Guid? InstallationId { get; init; }
}
