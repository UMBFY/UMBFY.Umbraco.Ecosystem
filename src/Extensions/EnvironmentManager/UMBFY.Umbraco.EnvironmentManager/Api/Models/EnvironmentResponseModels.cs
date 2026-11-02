namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class EnvironmentListResponseModel
{
    public required IReadOnlyList<EnvironmentResponseModel> Items { get; init; }

    public required int Total { get; init; }
}

public sealed class EnvironmentResponseModel
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required string Type { get; init; }

    public string? Endpoint { get; init; }

    public required bool IsEnabled { get; init; }

    public required bool IsProduction { get; init; }

    public required DateTimeOffset CreatedUtc { get; init; }

    public required DateTimeOffset UpdatedUtc { get; init; }

    public string? CreatedBy { get; init; }

    public string? UpdatedBy { get; init; }

    public required string AuthenticationType { get; init; }

    public string? CredentialReference { get; init; }

    public bool HasCredential { get; init; }

    public string? ExpectedRemoteIdentity { get; init; }

    public string? VerifiedRemoteIdentity { get; init; }

    public required string ConnectionStatus { get; init; }

    public DateTimeOffset? LastCheckedUtc { get; init; }

    public DateTimeOffset? LastSuccessfulConnectionUtc { get; init; }

    public string? DetectedUmbracoVersion { get; init; }

    public string? DetectedPackageVersion { get; init; }

    public int? DetectedProtocolVersion { get; init; }

    public string? LastHealthState { get; init; }

    public string? LastStatusDetail { get; init; }

    public required IReadOnlyList<string> DiscoveredCapabilities { get; init; }
}

public sealed class RegisterEnvironmentRequestModel
{
    public Guid? Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Type { get; init; } = "Custom";

    public string? Endpoint { get; init; }

    public bool IsEnabled { get; init; } = true;

    public string AuthenticationType { get; init; } = "None";

    public string? ExpectedRemoteIdentity { get; init; }

    /// <summary>Write-only. Never returned by GET responses.</summary>
    public string? ApiKey { get; init; }
}

public sealed class ConnectionProbeResponseModel
{
    public required string Status { get; init; }

    public required string Detail { get; init; }

    public string? RemoteIdentity { get; init; }

    public string? Compatibility { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? PackageVersion { get; init; }

    public int? ProtocolVersion { get; init; }

    public string? HealthOverall { get; init; }

    public required IReadOnlyList<HealthCheckResponseModel> HealthChecks { get; init; }

    public required IReadOnlyList<string> Capabilities { get; init; }

    public required DateTimeOffset CheckedUtc { get; init; }
}

public sealed class HealthCheckResponseModel
{
    public required string Key { get; init; }

    public required string State { get; init; }

    public required string Description { get; init; }
}

public sealed class EnvironmentCapabilitiesResponseModel
{
    public required Guid EnvironmentId { get; init; }

    public required IReadOnlyList<string> Capabilities { get; init; }
}

public sealed class EnvironmentSafetyStatusResponseModel
{
    public required bool RemoteMutationEnabled { get; init; }

    public required string DenialReason { get; init; }

    public required string Pipeline { get; init; }
}
