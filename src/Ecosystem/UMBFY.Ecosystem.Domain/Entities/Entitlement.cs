using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Commercial entitlement granted to an organization for a product.</summary>
public sealed class Entitlement
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid ProductId { get; set; }

    public Guid? PlanId { get; set; }

    public EntitlementSourceType SourceType { get; set; }

    public Guid SourceId { get; set; }

    public EntitlementStatus Status { get; set; } = EntitlementStatus.Pending;

    public DateTimeOffset? ValidFromUtc { get; set; }

    public DateTimeOffset? ValidUntilUtc { get; set; }

    public int InstallationLimit { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
