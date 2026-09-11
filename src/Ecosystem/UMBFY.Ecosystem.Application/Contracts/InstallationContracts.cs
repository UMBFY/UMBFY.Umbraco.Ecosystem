using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class InstallationRegistrationRequest
{
    public Guid? InstallationKey { get; init; }

    public string? OrganizationName { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public InstallationEnvironment Environment { get; init; } = InstallationEnvironment.Unknown;

    public IReadOnlyList<InstallationPackageDto> Packages { get; init; } = [];
}

public sealed class InstallationPackageDto
{
    public required string PackageId { get; init; }

    public required string Version { get; init; }
}

public sealed class InstallationRegistrationResult
{
    public required Guid InstallationId { get; init; }

    public required Guid InstallationKey { get; init; }

    public required string Credential { get; init; }

    public required Guid OrganizationId { get; init; }
}

public sealed class InstallationHeartbeatRequest
{
    public string? UmbracoVersion { get; init; }

    public string? HubVersion { get; init; }

    public InstallationEnvironment? Environment { get; init; }

    public IReadOnlyList<InstallationPackageDto> Packages { get; init; } = [];
}
