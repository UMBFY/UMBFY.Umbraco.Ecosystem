using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class SupportSubmission
{
    public Guid Id { get; set; }

    public Guid ClientSubmissionId { get; set; }

    /// <summary>Null when the submission was created from the customer portal without an installation.</summary>
    public Guid? InstallationId { get; set; }

    public Guid? OrganizationId { get; set; }

    public string? PackageId { get; set; }

    public string? PackageVersion { get; set; }

    public SupportSubmissionType Type { get; set; }

    public required string Title { get; set; }

    public required string Description { get; set; }

    public SupportSeverity? Severity { get; set; }

    public SupportSubmissionStatus Status { get; set; } = SupportSubmissionStatus.Received;

    public bool DiagnosticsIncluded { get; set; }

    public string? DiagnosticsJson { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public Guid? AssignedOperatorId { get; set; }

    public DateTimeOffset? AssignedUtc { get; set; }

    public Installation? Installation { get; set; }

    public ICollection<SupportAttachment> Attachments { get; set; } = new List<SupportAttachment>();
}
