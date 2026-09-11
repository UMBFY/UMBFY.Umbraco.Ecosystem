using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Foundation license record (no enforcement).</summary>
public sealed class License
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid ProductId { get; set; }

    public Guid? EntitlementId { get; set; }

    public Guid? InstallationId { get; set; }

    public Guid? PlanId { get; set; }

    public string? PackageId { get; set; }

    public LicenseStatus Status { get; set; } = LicenseStatus.Trial;

    public DateTimeOffset? ValidFromUtc { get; set; }

    public DateTimeOffset? ValidToUtc { get; set; }

    public DateTimeOffset? GraceUntilUtc { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
