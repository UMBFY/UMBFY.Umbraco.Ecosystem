using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class ProductPlan
{
    public Guid Id { get; set; }

    public Guid ProductId { get; set; }

    public required string Code { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }

    public BillingType BillingType { get; set; }

    public BillingInterval BillingInterval { get; set; }

    public int TrialDays { get; set; }

    public int InstallationLimit { get; set; }

    public required string EntitlementType { get; set; }

    /// <summary>JSON array of marketing feature bullets. Not used for authorization.</summary>
    public string? FeaturesJson { get; set; }

    /// <summary>
    /// JSON array of the package feature keys the plan includes (e.g. Starter Kit blocks, modules, looks and kits).
    /// Null means unrestricted for legacy whole-package contracts; packages requiring explicit grants (Inqivo)
    /// treat null as Free. Sent to installations with their licences and enforced by the package.
    /// </summary>
    public string? CapabilitiesJson { get; set; }

    /// <summary>
    /// JSON object of allowance key to total number (<c>{"content-studio.pages":5}</c>). An allowance is a lifetime
    /// total for a website, not a monthly one. A key that is missing is not limited on this plan.
    /// </summary>
    public string? AllowancesJson { get; set; }

    /// <summary>When true, customer portal shows contact-sales instead of checkout.</summary>
    public bool RequiresManualProvisioning { get; set; }

    public ProductPlanStatus Status { get; set; } = ProductPlanStatus.Draft;

    /// <summary>Compatibility flag kept in sync with <see cref="Status"/> (Active = true).</summary>
    public bool IsActive { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public void ApplyStatus(ProductPlanStatus status)
    {
        Status = status;
        IsActive = status == ProductPlanStatus.Active;
    }
}
