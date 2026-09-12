using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Organization or installation preferred release channel.</summary>
public sealed class PackageChannelPreference
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid? InstallationId { get; set; }

    public ReleaseChannel PreferredChannel { get; set; } = ReleaseChannel.Stable;

    public DateTimeOffset UpdatedUtc { get; set; }
}
