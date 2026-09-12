using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Internal UMBFY staff identity. Separate from customer PortalUser.</summary>
public sealed class UmbfyOperator
{
    public Guid Id { get; set; }

    public required string Email { get; set; }

    public required string DisplayName { get; set; }

    public required string PasswordHash { get; set; }

    public required string PasswordSalt { get; set; }

    public OperatorRole Role { get; set; } = OperatorRole.ReadOnly;

    public OperatorStatus Status { get; set; } = OperatorStatus.Active;

    public required string SecurityStamp { get; set; }

    public int FailedLoginCount { get; set; }

    public DateTimeOffset? LockoutEndUtc { get; set; }

    public DateTimeOffset? LastLoginUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public ICollection<OperatorAuthSession> Sessions { get; set; } = new List<OperatorAuthSession>();

    public bool CanAuthenticate =>
        Status == OperatorStatus.Active
        && (LockoutEndUtc is null || LockoutEndUtc <= DateTimeOffset.UtcNow);
}
