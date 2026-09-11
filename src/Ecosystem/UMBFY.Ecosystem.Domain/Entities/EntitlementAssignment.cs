namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class EntitlementAssignment
{
    public Guid Id { get; set; }

    public Guid EntitlementId { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid InstallationId { get; set; }

    public DateTimeOffset AssignedUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }
}
