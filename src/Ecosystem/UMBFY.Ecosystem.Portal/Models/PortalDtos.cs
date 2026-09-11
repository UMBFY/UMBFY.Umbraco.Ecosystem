namespace UMBFY.Ecosystem.Portal.Models;

public sealed class AuthResponseDto
{
    public Guid UserId { get; init; }

    public string Email { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string AccessToken { get; init; } = string.Empty;

    public DateTimeOffset ExpiresUtc { get; init; }

    public Guid DefaultOrganizationId { get; init; }

    public string RefreshToken { get; init; } = string.Empty;

    public Guid SessionId { get; init; }
}

public sealed class RegisterResponseDto
{
    public Guid UserId { get; init; }

    public string Email { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public bool VerificationRequired { get; init; }
}

public sealed class PortalUserDto
{
    public Guid Id { get; init; }

    public string Email { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public bool EmailVerified { get; init; }

    public DateTimeOffset? EmailVerifiedUtc { get; init; }

    public DateTimeOffset? PasswordChangedUtc { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? LastLoginUtc { get; init; }
}

public sealed class PortalAuthSessionDto
{
    public Guid Id { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset ExpiresUtc { get; init; }

    public DateTimeOffset? LastSeenUtc { get; init; }

    public string? UserAgent { get; init; }

    public bool IsCurrent { get; init; }
}

public sealed class PortalOrganizationDto
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public string Role { get; init; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; init; }

    public int InstallationCount { get; init; }

    public int MemberCount { get; init; }

    public int ActivePackageCount { get; init; }
}

public sealed class PortalMemberDto
{
    public Guid UserId { get; init; }

    public string Email { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string Role { get; init; } = string.Empty;

    public DateTimeOffset JoinedUtc { get; init; }
}

public sealed class PortalDashboardDto
{
    public Guid OrganizationId { get; init; }

    public string OrganizationName { get; init; } = string.Empty;

    public string HealthStatus { get; init; } = string.Empty;

    public PortalDashboardMetricsDto Metrics { get; init; } = new();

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
    public string Kind { get; init; } = string.Empty;

    public string Severity { get; init; } = string.Empty;

    public string Message { get; init; } = string.Empty;

    public Guid? RelatedId { get; init; }
}

public sealed class PortalInstallationDto
{
    public Guid Id { get; init; }

    public Guid InstallationKey { get; init; }

    public string? DisplayName { get; init; }

    public string? Domain { get; init; }

    public string Environment { get; init; } = string.Empty;

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public string Status { get; init; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? LastSeenUtc { get; init; }

    public IReadOnlyList<PortalInstallationPackageDto> Packages { get; init; } = [];
}

public sealed class PortalInstallationPackageDto
{
    public string PackageId { get; init; } = string.Empty;

    public string Version { get; init; } = string.Empty;

    public string? Name { get; init; }

    public string? LicenseHumanStatus { get; init; }
}

public sealed class PortalPackageDto
{
    public string PackageId { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string? LatestStableVersion { get; init; }

    public string? DocumentationUrl { get; init; }

    public string CatalogStatus { get; init; } = string.Empty;

    public bool Installed { get; init; }

    public IReadOnlyList<string> InstalledVersions { get; init; } = [];

    public bool HasLicense { get; init; }

    public string? LicenseHumanStatus { get; init; }
}

public sealed class PortalLicenseDto
{
    public Guid Id { get; init; }

    public Guid ProductId { get; init; }

    public string? ProductName { get; init; }

    public string? ProductSku { get; init; }

    public string Status { get; init; } = string.Empty;

    public string HumanStatus { get; init; } = string.Empty;

    public DateTimeOffset? ValidFromUtc { get; init; }

    public DateTimeOffset? ValidToUtc { get; init; }
}

public sealed class PortalSupportDto
{
    public Guid Id { get; init; }

    public Guid ClientSubmissionId { get; init; }

    public Guid? InstallationId { get; init; }

    public string? PackageId { get; init; }

    public string? PackageVersion { get; init; }

    public string Type { get; init; } = string.Empty;

    public string Title { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public string? Severity { get; init; }

    public string Status { get; init; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset UpdatedUtc { get; init; }
}

public sealed class CreateSupportRequest
{
    public required string Title { get; init; }

    public required string Description { get; init; }

    public required string Type { get; init; }

    public string? Severity { get; init; }

    public string? PackageId { get; init; }

    public string? PackageVersion { get; init; }

    public Guid? InstallationId { get; init; }
}
