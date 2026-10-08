using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Stores credentials for outbound connections using protected (non-plaintext) persistence.
/// </summary>
public interface IEnvironmentCredentialStore
{
    Task<string> SaveApiKeyAsync(
        Guid environmentId,
        string apiKey,
        CancellationToken cancellationToken = default);

    Task<string?> GetApiKeyAsync(
        Guid environmentId,
        string credentialReference,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid environmentId, CancellationToken cancellationToken = default);

    /// <summary>Non-secret metadata for an active credential. Never returns plaintext.</summary>
    Task<StoredCredentialMetadata?> GetMetadataAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default);
}

/// <summary>Non-secret stored credential metadata.</summary>
public sealed record StoredCredentialMetadata(
    Guid EnvironmentId,
    string CredentialReference,
    AuthenticationType AuthenticationType,
    DateTimeOffset UpdatedUtc,
    bool HasSecret);
