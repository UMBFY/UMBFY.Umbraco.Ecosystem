using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

/// <summary>
/// Registration payload for a local environment record plus non-secret connection configuration.
/// Does not grant remote mutation rights.
/// </summary>
public sealed class EnvironmentRegistrationRequest
{
    public EnvironmentRegistrationRequest(
        string name,
        EnvironmentType type,
        Uri? endpoint = null,
        bool isEnabled = true,
        Guid? id = null,
        AuthenticationType authenticationType = AuthenticationType.None,
        string? expectedRemoteIdentity = null,
        string? apiKey = null)
    {
        Id = id is null || id == Guid.Empty ? Guid.NewGuid() : id.Value;
        Name = Ensure.NotEmpty(name, nameof(name));
        Type = type;
        Endpoint = endpoint;
        IsEnabled = isEnabled;
        AuthenticationType = authenticationType;
        ExpectedRemoteIdentity = string.IsNullOrWhiteSpace(expectedRemoteIdentity) ? null : expectedRemoteIdentity.Trim();
        ApiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey;
    }

    public Guid Id { get; }

    public string Name { get; }

    public EnvironmentType Type { get; }

    public Uri? Endpoint { get; }

    public bool IsEnabled { get; }

    public AuthenticationType AuthenticationType { get; }

    public string? ExpectedRemoteIdentity { get; }

    /// <summary>Transient secret supplied at write time. Never persisted on the domain model itself.</summary>
    public string? ApiKey { get; }
}
