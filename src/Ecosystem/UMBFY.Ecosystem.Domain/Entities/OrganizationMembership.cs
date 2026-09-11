using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class OrganizationMembership
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid UserId { get; set; }

    public OrganizationMembershipRole Role { get; set; } = OrganizationMembershipRole.Member;

    public DateTimeOffset CreatedUtc { get; set; }

    public Organization? Organization { get; set; }

    public PortalUser? User { get; set; }

    public bool MeetsMinimumRole(OrganizationMembershipRole minimumRole) =>
        Role >= minimumRole;
}
