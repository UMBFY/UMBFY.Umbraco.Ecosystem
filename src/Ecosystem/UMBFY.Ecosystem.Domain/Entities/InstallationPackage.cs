namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class InstallationPackage
{
    public Guid InstallationId { get; set; }

    public required string PackageId { get; set; }

    public required string Version { get; set; }

    public DateTimeOffset FirstSeenUtc { get; set; }

    public DateTimeOffset LastSeenUtc { get; set; }

    public string? LastReportedHubVersion { get; set; }

    public string? LastReportedUmbracoVersion { get; set; }

    public Enums.InstallationPackageReportingStatus ReportingStatus { get; set; }
        = Enums.InstallationPackageReportingStatus.Reported;

    public Installation? Installation { get; set; }
}
