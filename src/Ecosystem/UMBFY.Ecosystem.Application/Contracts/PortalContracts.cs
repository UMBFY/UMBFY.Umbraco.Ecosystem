using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class PortalRegisterRequest
{
    public required string Email { get; init; }

    public required string DisplayName { get; init; }

    public required string Password { get; init; }

    public string? OrganizationName { get; init; }
}

public sealed class PortalLoginRequest
{
    public required string Email { get; init; }

    public required string Password { get; init; }
}

public sealed class PortalAuthResult
{
    public required Guid UserId { get; init; }

    public required string Email { get; init; }

    public required string DisplayName { get; init; }

    public required string AccessToken { get; init; }

    public required DateTimeOffset ExpiresUtc { get; init; }

    public required Guid DefaultOrganizationId { get; init; }
}

public sealed class PortalUserDto
{
    public required Guid Id { get; init; }

    public required string Email { get; init; }

    public required string DisplayName { get; init; }

    public required string Status { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? LastLoginUtc { get; init; }
}

public sealed class PortalOrganizationDto
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required string Status { get; init; }

    public required string Role { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public int InstallationCount { get; set; }

    public int MemberCount { get; set; }

    public int ActivePackageCount { get; set; }
}

public sealed class PortalMemberDto
{
    public required Guid UserId { get; init; }

    public required string Email { get; init; }

    public required string DisplayName { get; init; }

    public required string Role { get; init; }

    public DateTimeOffset JoinedUtc { get; init; }
}

public sealed class PortalInstallationDto
{
    public required Guid Id { get; init; }

    public required Guid InstallationKey { get; init; }

    public string? DisplayName { get; init; }

    public string? Domain { get; init; }

    public required string Environment { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public required string Status { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? LastSeenUtc { get; init; }

    public IReadOnlyList<PortalInstallationPackageDto> Packages { get; init; } = [];
}

public sealed class PortalInstallationPackageDto
{
    public required string PackageId { get; init; }

    public required string Version { get; init; }

    public string? Name { get; init; }

    public string? LicenseHumanStatus { get; init; }
}

public sealed class PortalLicenseDto
{
    public required Guid Id { get; init; }

    public required Guid ProductId { get; init; }

    public string? ProductName { get; init; }

    public string? ProductSku { get; init; }

    public required string Status { get; init; }

    public required string HumanStatus { get; init; }

    public DateTimeOffset? ValidFromUtc { get; init; }

    public DateTimeOffset? ValidToUtc { get; init; }
}

public sealed class PortalPackageDto
{
    public required string PackageId { get; init; }

    public required string Name { get; init; }

    public string? Description { get; init; }

    public string? LatestStableVersion { get; init; }

    public string? DocumentationUrl { get; init; }

    public required string CatalogStatus { get; init; }

    public bool Installed { get; init; }

    public IReadOnlyList<string> InstalledVersions { get; init; } = [];

    public bool HasLicense { get; init; }

    public string? LicenseHumanStatus { get; init; }
}

public sealed class PortalSupportDto
{
    public required Guid Id { get; init; }

    public required Guid ClientSubmissionId { get; init; }

    public Guid? InstallationId { get; init; }

    public string? PackageId { get; init; }

    public string? PackageVersion { get; init; }

    public required string Type { get; init; }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public string? Severity { get; init; }

    public required string Status { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset UpdatedUtc { get; init; }
}

public sealed class PortalSupportCreateRequest
{
    public required string Title { get; init; }

    public required string Description { get; init; }

    public SupportSubmissionType Type { get; init; } = SupportSubmissionType.GeneralFeedback;

    public SupportSeverity? Severity { get; init; }

    public string? PackageId { get; init; }

    public string? PackageVersion { get; init; }

    public Guid? InstallationId { get; init; }
}

public sealed class PortalDashboardDto
{
    public required Guid OrganizationId { get; init; }

    public required string OrganizationName { get; init; }

    public required string HealthStatus { get; init; }

    public required PortalDashboardMetricsDto Metrics { get; init; }

    public IReadOnlyList<PortalAttentionItemDto> AttentionItems { get; init; } = [];

    public IReadOnlyList<PortalInstallationDto> Installations { get; init; } = [];

    public IReadOnlyList<PortalSupportDto> RecentSupport { get; init; } = [];
}

public sealed class PortalDashboardMetricsDto
{
    public int InstallationCount { get; init; }

    public int ActiveInstallationCount { get; init; }

    public int ActivePackageCount { get; init; }

    public int LicenseCount { get; init; }

    public string LicenseHealth { get; init; } = "Healthy";

    public int OpenSupportCount { get; init; }
}

public sealed class PortalAttentionItemDto
{
    public required string Kind { get; init; }

    public required string Severity { get; init; }

    public required string Message { get; init; }

    public Guid? RelatedId { get; init; }
}

/// <summary>Human-facing license status for the customer portal.</summary>
public static class PortalLicenseHumanStatus
{
    public const string Active = "Active";
    public const string Trial = "Trial";
    public const string ExpiringSoon = "ExpiringSoon";
    public const string Expired = "Expired";
    public const string Suspended = "Suspended";
    public const string Invalid = "Invalid";

    public static string FromLicense(LicenseStatus status, DateTimeOffset? validToUtc, DateTimeOffset utcNow)
    {
        if (status == LicenseStatus.Revoked)
        {
            return Suspended;
        }

        if (status == LicenseStatus.Expired
            || (validToUtc is { } ended && ended < utcNow))
        {
            return Expired;
        }

        if (validToUtc is { } ends
            && ends >= utcNow
            && ends <= utcNow.AddDays(30)
            && (status == LicenseStatus.Active || status == LicenseStatus.Trial))
        {
            return ExpiringSoon;
        }

        return status switch
        {
            LicenseStatus.Active => Active,
            LicenseStatus.Trial => Trial,
            _ => Invalid,
        };
    }
}
