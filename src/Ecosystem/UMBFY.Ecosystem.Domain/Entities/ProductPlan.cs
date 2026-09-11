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

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
