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

    /// <summary>
    /// Set when this entitlement came from a bundle: the entitlement for the plan that was bought.
    /// Null for one bought or granted directly.
    /// </summary>
    /// <remarks>
    /// Recorded rather than inferred, so a bundle's parts can be shown as what they are, and so
    /// revoking or expiring the purchase can find everything it paid for. It is not the source id:
    /// (OrganizationId, SourceType, SourceId) is unique, and every part of one bundle would collide
    /// on it.
    /// </remarks>
    public Guid? ParentEntitlementId { get; set; }

    public EntitlementStatus Status { get; set; } = EntitlementStatus.Pending;

    public DateTimeOffset? ValidFromUtc { get; set; }

    public DateTimeOffset? ValidUntilUtc { get; set; }

    public int InstallationLimit { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
