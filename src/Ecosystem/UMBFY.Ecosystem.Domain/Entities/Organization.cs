using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class Organization
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public OrganizationStatus Status { get; set; } = OrganizationStatus.Active;

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public void Suspend(DateTimeOffset utcNow)
    {
        EnsureNotArchived();
        Status = OrganizationStatus.Suspended;
        UpdatedUtc = utcNow;
    }

    public void Activate(DateTimeOffset utcNow)
    {
        EnsureNotArchived();
        Status = OrganizationStatus.Active;
        UpdatedUtc = utcNow;
    }

    public void Archive(DateTimeOffset utcNow)
    {
        Status = OrganizationStatus.Archived;
        UpdatedUtc = utcNow;
    }

    public bool CanAcceptInstallations => Status == OrganizationStatus.Active;

    public ICollection<OrganizationMembership> Memberships { get; set; } = new List<OrganizationMembership>();

    private void EnsureNotArchived()
    {
        if (Status == OrganizationStatus.Archived)
        {
            throw new InvalidOperationException("Archived organizations cannot change status.");
        }
    }
}
