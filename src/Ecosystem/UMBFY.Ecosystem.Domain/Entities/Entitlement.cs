namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Foundation entitlement claim (no enforcement).</summary>
public sealed class Entitlement
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid? LicenseId { get; set; }

    public required string FeatureKey { get; set; }

    public int? Quantity { get; set; }

    public DateTimeOffset? ValidFromUtc { get; set; }

    public DateTimeOffset? ValidToUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
