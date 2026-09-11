using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Central package release metadata. Ecosystem is source of truth for update decisions.</summary>
public sealed class PackageRelease
{
    public Guid Id { get; set; }

    public required string PackageId { get; set; }

    public required string Version { get; set; }

    public ReleaseChannel Channel { get; set; } = ReleaseChannel.Stable;

    public ReleasePublicationStatus Status { get; set; } = ReleasePublicationStatus.Draft;

    public PackageSupportStatus SupportStatus { get; set; } = PackageSupportStatus.Supported;

    public DateTimeOffset? ReleasedUtc { get; set; }

    /// <summary>NuGet VersionRange string, e.g. [17.0.0,19.0.0).</summary>
    public required string SupportedUmbracoRange { get; set; }

    public string? MinimumHubVersion { get; set; }

    public string? Summary { get; set; }

    public string? ChangesMarkdown { get; set; }

    public string? FixesMarkdown { get; set; }

    public string? BreakingChangesMarkdown { get; set; }

    public string? UpgradeNotesMarkdown { get; set; }

    public string? ChangelogUrl { get; set; }

    public string? PackageDownloadUrl { get; set; }

    public string? NugetPackageId { get; set; }

    public bool IsSecurityUpdate { get; set; }

    public bool IsCritical { get; set; }

    public bool IsBreakingChange { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public DateTimeOffset? PublishedUtc { get; set; }
}
