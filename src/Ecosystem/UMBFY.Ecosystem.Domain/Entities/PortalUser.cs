using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class PortalUser
{
    public const int EmailMaxLength = 320;
    public const int DisplayNameMaxLength = 200;
    public const int PasswordMinLength = 12;
    public const int PasswordMaxLength = 128;
    public const int OrganizationNameMaxLength = 200;

    public Guid Id { get; set; }

    public required string Email { get; set; }

    public required string DisplayName { get; set; }

    public required string PasswordHash { get; set; }

    public required string PasswordSalt { get; set; }

    /// <summary>Incremented/rotated to invalidate outstanding access tokens.</summary>
    public required string SecurityStamp { get; set; }

    public PortalUserStatus Status { get; set; } = PortalUserStatus.PendingVerification;

    public int FailedLoginCount { get; set; }

    public DateTimeOffset? LockoutEndUtc { get; set; }

    public DateTimeOffset? EmailVerifiedUtc { get; set; }

    public DateTimeOffset? PasswordChangedUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public DateTimeOffset? LastLoginUtc { get; set; }

    public ICollection<OrganizationMembership> Memberships { get; set; } = new List<OrganizationMembership>();

    public ICollection<PortalSecurityToken> SecurityTokens { get; set; } = new List<PortalSecurityToken>();

    public ICollection<PortalAuthSession> AuthSessions { get; set; } = new List<PortalAuthSession>();

    public bool IsEmailVerified => EmailVerifiedUtc is not null;

    public bool CanAuthenticate(DateTimeOffset utcNow) =>
        Status == PortalUserStatus.Active
        && (LockoutEndUtc is null || LockoutEndUtc <= utcNow);

    public bool IsLockedOut(DateTimeOffset utcNow) =>
        Status == PortalUserStatus.Locked
        || (LockoutEndUtc is not null && LockoutEndUtc > utcNow);

    public static string CreateSecurityStamp() => Guid.NewGuid().ToString("N");
}
