using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Hashed, purpose-bound, single-use security token (email verify / password reset).</summary>
public sealed class PortalSecurityToken
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public PortalUser? User { get; set; }

    public PortalSecurityTokenPurpose Purpose { get; set; }

    /// <summary>SHA-256 hash of the opaque token value (never store raw).</summary>
    public required string TokenHash { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset ExpiresUtc { get; set; }

    public DateTimeOffset? ConsumedUtc { get; set; }

    public bool IsActive(DateTimeOffset utcNow) =>
        ConsumedUtc is null && ExpiresUtc > utcNow;
}
