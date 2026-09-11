using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class PackageReleaseDto
{
    public required Guid Id { get; init; }

    public required string PackageId { get; init; }

    public required string Version { get; init; }

    public required string Channel { get; init; }

    public required string Status { get; init; }

    public required string SupportStatus { get; init; }

    public DateTimeOffset? ReleasedUtc { get; init; }

    public required string SupportedUmbracoRange { get; init; }

    public string? MinimumHubVersion { get; init; }

    public string? Summary { get; init; }

    public string? ChangesMarkdown { get; init; }

    public string? FixesMarkdown { get; init; }

    public string? BreakingChangesMarkdown { get; init; }

    public string? UpgradeNotesMarkdown { get; init; }

    public string? ChangelogUrl { get; init; }

    public string? PackageDownloadUrl { get; init; }

    public string? NugetPackageId { get; init; }

    public bool IsSecurityUpdate { get; init; }

    public bool IsCritical { get; init; }

    public bool IsBreakingChange { get; init; }
}

public sealed class PackageUpdateEvaluationDto
{
    public required string PackageId { get; init; }

    public string? PackageName { get; init; }

    public required string Status { get; init; }

    public string? InstalledVersion { get; init; }

    public string? LatestCompatibleVersion { get; init; }

    public string? LatestStableVersion { get; init; }

    public string? LatestPreviewVersion { get; init; }

    public required string Channel { get; init; }

    public bool SecurityUpdateAvailable { get; init; }

    public bool CriticalUpdateAvailable { get; init; }

    public bool BreakingChange { get; init; }

    public required string Reason { get; init; }

    public string? ReleaseNotesSummary { get; init; }

    public Guid? RecommendedReleaseId { get; init; }
}

public sealed class InstallationUpdatesDto
{
    public required Guid InstallationId { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public required string PreferredChannel { get; init; }

    public required IReadOnlyList<PackageUpdateEvaluationDto> Packages { get; init; }

    public DateTimeOffset EvaluatedUtc { get; init; }

    public bool UpdateStatusAvailable { get; init; } = true;
}

public sealed class PublishPackageReleaseRequest
{
    public required string PackageId { get; init; }

    public required string Version { get; init; }

    public string Channel { get; init; } = nameof(ReleaseChannel.Stable);

    public string SupportedUmbracoRange { get; init; } = "[17.0.0,19.0.0)";

    public string? MinimumHubVersion { get; init; }

    public string? Summary { get; init; }

    public string? ChangesMarkdown { get; init; }

    public string? FixesMarkdown { get; init; }

    public string? BreakingChangesMarkdown { get; init; }

    public string? UpgradeNotesMarkdown { get; init; }

    public string? ChangelogUrl { get; init; }

    public string? PackageDownloadUrl { get; init; }

    public string? NugetPackageId { get; init; }

    public bool IsSecurityUpdate { get; init; }

    public bool IsCritical { get; init; }

    public bool IsBreakingChange { get; init; }

    public bool PublishImmediately { get; init; } = true;
}
