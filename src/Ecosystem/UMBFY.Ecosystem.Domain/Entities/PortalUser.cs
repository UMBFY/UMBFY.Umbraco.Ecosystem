using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class PortalUser
{
    public Guid Id { get; set; }

    public required string Email { get; set; }

    public required string DisplayName { get; set; }

    public required string PasswordHash { get; set; }

    public required string PasswordSalt { get; set; }

    public PortalUserStatus Status { get; set; } = PortalUserStatus.Active;

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public DateTimeOffset? LastLoginUtc { get; set; }

    public ICollection<OrganizationMembership> Memberships { get; set; } = new List<OrganizationMembership>();

    public bool CanAuthenticate => Status == PortalUserStatus.Active;
}
