namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Server-side refresh/session record. Refresh token stored hashed only.</summary>
public sealed class PortalAuthSession
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public PortalUser? User { get; set; }

    public required string RefreshTokenHash { get; set; }

    public required string SecurityStamp { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset ExpiresUtc { get; set; }

    public DateTimeOffset? RevokedUtc { get; set; }

    public DateTimeOffset? LastSeenUtc { get; set; }

    public string? UserAgent { get; set; }

    public string? IpAddress { get; set; }

    public bool IsActive(DateTimeOffset utcNow) =>
        RevokedUtc is null && ExpiresUtc > utcNow;
}
