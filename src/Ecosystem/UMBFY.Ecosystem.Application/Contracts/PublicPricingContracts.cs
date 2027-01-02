namespace UMBFY.Ecosystem.Application.Contracts;

/// <summary>
/// The catalogue as anyone may see it, without signing in: active products, their active plans and active prices.
/// A dedicated shape, so a field added to the signed-in catalogue is never published by accident.
/// </summary>
public sealed class PublicPricingProductDto
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public string? PackageId { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? IconUrl { get; init; }

    public IReadOnlyList<PublicPricingPlanDto> Plans { get; init; } = [];
}

public sealed class PublicPricingPlanDto
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    /// <summary>The plan's billing type as the signed-in catalogue reports it (Subscription, PerpetualPurchase, Trial, Free).</summary>
    public required string BillingType { get; init; }

    public required string BillingInterval { get; init; }

    public int TrialDays { get; init; }

    public int InstallationLimit { get; init; }

    public bool RequiresManualProvisioning { get; init; }

    public IReadOnlyList<string> Features { get; init; } = [];

    public IReadOnlyList<PublicPricingPriceDto> Prices { get; init; } = [];

    public IReadOnlyList<PortalPlanCapabilityDto> Capabilities { get; init; } = [];
}

public sealed class PublicPricingPriceDto
{
    public required long AmountMinorUnits { get; init; }

    public required string Currency { get; init; }

    public required string BillingInterval { get; init; }
}
