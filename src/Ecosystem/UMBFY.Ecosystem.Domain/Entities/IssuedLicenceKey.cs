namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>
/// An offline licence key issued from UMBFY Admin for a customer's production domain (for sites that do not use the
/// UMBFY Hub subscription, e.g. agency-hosted sites). Kept so the key can be copied again and audited.
/// </summary>
public sealed class IssuedLicenceKey
{
    public Guid Id { get; set; }

    /// <summary>The licence id written into the key (e.g. <c>sk-1a2b…</c>).</summary>
    public required string LicenceId { get; set; }

    public Guid ProductId { get; set; }

    public Guid PlanId { get; set; }

    public Guid? OrganizationId { get; set; }

    public string? CustomerName { get; set; }

    /// <summary>JSON array of licensed production domains.</summary>
    public required string DomainsJson { get; set; }

    /// <summary>JSON array of extra staging / UAT hosts.</summary>
    public string? NonProductionHostsJson { get; set; }

    /// <summary>JSON array of the capabilities written into the key.</summary>
    public required string CapabilitiesJson { get; set; }

    /// <summary>The signing key id (packages trust keys by this id).</summary>
    public required string KeyId { get; set; }

    public DateTimeOffset IssuedUtc { get; set; }

    public DateTimeOffset ExpiresUtc { get; set; }

    public Guid? IssuedByOperatorId { get; set; }

    public string? IssuedByEmail { get; set; }

    /// <summary>The licence key itself (<c>UMBFY1.…</c>).</summary>
    public required string LicenceKey { get; set; }
}
