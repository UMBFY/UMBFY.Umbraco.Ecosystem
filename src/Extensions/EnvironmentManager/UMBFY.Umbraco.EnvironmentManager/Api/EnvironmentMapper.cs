using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

internal static class EnvironmentMapper
{
    public static EnvironmentResponseModel Map(ManagedEnvironment environment) =>
        new()
        {
            Id = environment.Id,
            Name = environment.Name,
            Type = environment.Type.ToString(),
            Endpoint = environment.Endpoint?.AbsoluteUri,
            IsEnabled = environment.IsEnabled,
            IsProduction = environment.IsProduction,
            CreatedUtc = environment.CreatedUtc,
            UpdatedUtc = environment.UpdatedUtc,
            CreatedBy = environment.CreatedBy,
            UpdatedBy = environment.UpdatedBy,
            AuthenticationType = environment.Connection.AuthenticationType.ToString(),
            CredentialReference = environment.Connection.CredentialReference,
            HasCredential = environment.Connection.HasCredentialReference,
            ExpectedRemoteIdentity = environment.Connection.ExpectedRemoteIdentity,
            VerifiedRemoteIdentity = environment.Connection.VerifiedRemoteIdentity,
            ConnectionStatus = ConnectionDisplayStatus.ForEnvironment(environment).ToString(),
            LastCheckedUtc = environment.Connection.LastCheckedUtc,
            LastSuccessfulConnectionUtc = environment.Connection.LastSuccessfulConnectionUtc,
            DetectedUmbracoVersion = environment.Connection.DetectedUmbracoVersion,
            DetectedPackageVersion = environment.Connection.DetectedPackageVersion,
            DetectedProtocolVersion = environment.Connection.DetectedProtocolVersion,
            LastHealthState = environment.Connection.LastHealthState?.ToString(),
            LastStatusDetail = environment.Connection.LastStatusDetail,
            DiscoveredCapabilities = environment.Connection.DiscoveredCapabilities,
        };

    public static ConnectionProbeResponseModel Map(ConnectionProbeResult probe) =>
        new()
        {
            Status = probe.Status.ToString(),
            Detail = probe.Detail,
            RemoteIdentity = probe.RemoteIdentity?.Value,
            Compatibility = probe.Compatibility?.ToString(),
            UmbracoVersion = probe.UmbracoVersion,
            PackageVersion = probe.PackageVersion,
            ProtocolVersion = probe.ProtocolVersion,
            HealthOverall = probe.Health?.Overall.ToString(),
            HealthChecks = (probe.Health?.Checks ?? Array.Empty<Domain.Health.HealthCheckResult>())
                .Select(c => new HealthCheckResponseModel
                {
                    Key = c.Key,
                    State = c.State.ToString(),
                    Description = c.Description,
                })
                .ToArray(),
            Capabilities = probe.Capabilities,
            CheckedUtc = probe.CheckedUtc,
        };
}
