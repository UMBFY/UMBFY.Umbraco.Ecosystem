using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Tracks whether an update alert was dismissed for an installation/package.</summary>
public sealed class PackageUpdateNotificationState
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid InstallationId { get; set; }

    public required string PackageId { get; set; }

    public required string TargetVersion { get; set; }

    public PackageUpdateStatus Status { get; set; }

    public DateTimeOffset FirstSeenUtc { get; set; }

    public DateTimeOffset LastSeenUtc { get; set; }

    public DateTimeOffset? DismissedUtc { get; set; }

    public DateTimeOffset? AcknowledgedUtc { get; set; }
}
