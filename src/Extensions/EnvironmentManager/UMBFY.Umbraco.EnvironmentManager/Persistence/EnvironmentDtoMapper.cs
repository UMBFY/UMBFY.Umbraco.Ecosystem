using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

internal static class EnvironmentDtoMapper
{
    public static ManagedEnvironment ToDomain(EnvironmentDto dto)
    {
        Uri? endpoint = null;
        if (!string.IsNullOrWhiteSpace(dto.EndpointUrl)
            && Uri.TryCreate(dto.EndpointUrl, UriKind.Absolute, out var parsed))
        {
            endpoint = parsed;
        }

        string[] capabilities = string.IsNullOrWhiteSpace(dto.DiscoveredCapabilities)
            ? Array.Empty<string>()
            : dto.DiscoveredCapabilities.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var connection = new EnvironmentConnectionState(
            (AuthenticationType)dto.AuthenticationType,
            dto.CredentialReference,
            dto.ExpectedRemoteIdentity,
            dto.VerifiedRemoteIdentity,
            (ConnectionStatus)dto.ConnectionStatus,
            dto.LastCheckedUtc is null ? null : DateTime.SpecifyKind(dto.LastCheckedUtc.Value, DateTimeKind.Utc),
            dto.LastSuccessfulConnectionUtc is null
                ? null
                : DateTime.SpecifyKind(dto.LastSuccessfulConnectionUtc.Value, DateTimeKind.Utc),
            dto.DetectedUmbracoVersion,
            dto.DetectedPackageVersion,
            dto.DetectedProtocolVersion,
            dto.LastHealthState is null ? null : (HealthState)dto.LastHealthState.Value,
            dto.LastStatusDetail,
            capabilities);

        return new ManagedEnvironment(
            dto.Id,
            dto.Name,
            (EnvironmentType)dto.EnvironmentType,
            endpoint,
            dto.IsEnabled,
            DateTime.SpecifyKind(dto.CreatedUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(dto.UpdatedUtc, DateTimeKind.Utc),
            dto.CreatedBy,
            dto.UpdatedBy,
            connection);
    }

    public static EnvironmentDto ToDto(ManagedEnvironment environment) =>
        new()
        {
            Id = environment.Id,
            Name = environment.Name,
            EnvironmentType = (int)environment.Type,
            EndpointUrl = environment.Endpoint?.AbsoluteUri,
            IsEnabled = environment.IsEnabled,
            CreatedUtc = environment.CreatedUtc.UtcDateTime,
            UpdatedUtc = environment.UpdatedUtc.UtcDateTime,
            CreatedBy = environment.CreatedBy,
            UpdatedBy = environment.UpdatedBy,
            AuthenticationType = (int)environment.Connection.AuthenticationType,
            CredentialReference = environment.Connection.CredentialReference,
            ExpectedRemoteIdentity = environment.Connection.ExpectedRemoteIdentity,
            VerifiedRemoteIdentity = environment.Connection.VerifiedRemoteIdentity,
            ConnectionStatus = (int)environment.Connection.Status,
            LastCheckedUtc = environment.Connection.LastCheckedUtc?.UtcDateTime,
            LastSuccessfulConnectionUtc = environment.Connection.LastSuccessfulConnectionUtc?.UtcDateTime,
            DetectedUmbracoVersion = environment.Connection.DetectedUmbracoVersion,
            DetectedPackageVersion = environment.Connection.DetectedPackageVersion,
            DetectedProtocolVersion = environment.Connection.DetectedProtocolVersion,
            LastHealthState = environment.Connection.LastHealthState is null
                ? null
                : (int)environment.Connection.LastHealthState.Value,
            LastStatusDetail = environment.Connection.LastStatusDetail,
            DiscoveredCapabilities = environment.Connection.DiscoveredCapabilities.Count == 0
                ? null
                : string.Join(',', environment.Connection.DiscoveredCapabilities),
        };
}
