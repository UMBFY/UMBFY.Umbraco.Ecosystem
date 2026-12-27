using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Read-only client for contacting a remote Environment Manager installation.</summary>
public interface IRemoteEnvironmentClient
{
    Task<RemoteIdentityResponse> GetIdentityAsync(
        RemoteConnectionRequest request,
        CancellationToken cancellationToken = default);

    Task<EnvironmentHealthReport> GetHealthAsync(
        RemoteConnectionRequest request,
        CancellationToken cancellationToken = default);

    Task<RemoteCapabilitiesResponse> GetCapabilitiesAsync(
        RemoteConnectionRequest request,
        CancellationToken cancellationToken = default);

    Task<EnvironmentSnapshot> GetSnapshotAsync(
        RemoteConnectionRequest request,
        ContentScope? scope = null,
        CancellationToken cancellationToken = default);
}

public sealed record RemoteConnectionRequest(
    Uri Endpoint,
    AuthenticationType AuthenticationType,
    string? ApiKey);

public sealed record RemoteIdentityResponse(
    string Identity,
    string? DisplayName,
    string? EnvironmentType,
    int ProtocolVersion,
    string PackageVersion,
    string UmbracoVersion);

public sealed record RemoteCapabilitiesResponse(
    int ProtocolVersion,
    IReadOnlyList<string> Capabilities);
