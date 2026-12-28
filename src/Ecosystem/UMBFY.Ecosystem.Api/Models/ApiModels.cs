using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Api.Models;

public sealed class RegisterInstallationBody
{
    public Guid? InstallationKey { get; set; }

    public string? OrganizationName { get; set; }

    public string? UmbracoVersion { get; set; }

    public string? HubVersion { get; set; }

    public InstallationEnvironment Environment { get; set; } = InstallationEnvironment.Unknown;

    public List<PackageInventoryBody>? Packages { get; set; }
}

public sealed class PackageInventoryBody
{
    public string? PackageId { get; set; }

    public string? Version { get; set; }
}

public sealed class HeartbeatBody
{
    public string? UmbracoVersion { get; set; }

    public string? HubVersion { get; set; }

    public InstallationEnvironment? Environment { get; set; }

    public List<PackageInventoryBody>? Packages { get; set; }
}

public sealed class StartActivationBody
{
    public string? DisplayName { get; set; }

    public string? Domain { get; set; }
}

public sealed class SupportSubmissionBody
{
    public Guid ClientSubmissionId { get; set; }

    public string? PackageId { get; set; }

    public string? PackageVersion { get; set; }

    public SupportSubmissionType Type { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public SupportSeverity? Severity { get; set; }

    public bool DiagnosticsIncluded { get; set; }

    public string? DiagnosticsJson { get; set; }
}

public sealed class RatingBody
{
    public string UserKeyHash { get; set; } = string.Empty;

    public int Score { get; set; }

    public string? Comment { get; set; }
}

/// <summary>A report from a website that is not connected to UMBFY (see <c>PublicSupportReportRules</c>).</summary>
public sealed class PublicSupportReportBody
{
    public Guid ClientSubmissionId { get; set; }

    public SupportSubmissionType Type { get; set; }

    public string? Title { get; set; }

    public string? Description { get; set; }

    public SupportSeverity? Severity { get; set; }

    public string? PackageId { get; set; }

    public string? PackageVersion { get; set; }

    public string? UmbracoVersion { get; set; }

    public string? HubVersion { get; set; }

    public List<string>? InstalledPackages { get; set; }

    public string? ContactEmail { get; set; }

    public bool DiagnosticsIncluded { get; set; }

    public string? DiagnosticsJson { get; set; }
}

/// <summary>Anonymous usage report (see <c>AnonymousUsageRules</c>).</summary>
public sealed class AnonymousUsageBody
{
    public Guid AnonymousId { get; set; }

    public string? UmbracoVersion { get; set; }

    public string? HubVersion { get; set; }

    public string? Environment { get; set; }

    public List<AnonymousUsagePackageBody>? Packages { get; set; }
}

public sealed class AnonymousUsagePackageBody
{
    public string? Id { get; set; }

    public string? Version { get; set; }
}
