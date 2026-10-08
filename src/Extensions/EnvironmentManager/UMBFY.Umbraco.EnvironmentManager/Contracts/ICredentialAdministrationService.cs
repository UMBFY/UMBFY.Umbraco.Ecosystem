using UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface ICredentialAdministrationService
{
    Task<IReadOnlyList<CredentialMetadata>> ListCredentialMetadataAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default);

    Task<CredentialRotationResult> RotateApiKeyAsync(
        Guid environmentId,
        string actor,
        CancellationToken cancellationToken = default);

    Task RevokeApiKeyAsync(
        Guid environmentId,
        string actor,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates an inbound RemoteProtocol API key for this host.
    /// Stored under <see cref="EnvironmentManagerConstants.LocalInboundCredentialEnvironmentId"/>.
    /// Plaintext returned once; RemoteProtocol accepts config RemoteApiKey OR this stored key.
    /// </summary>
    Task<CredentialRotationResult> GenerateLocalRemoteApiKeyAsync(
        string actor,
        CancellationToken cancellationToken = default);

    /// <summary>Validates a provided inbound API key against stored inbound credential (not config).</summary>
    Task<bool> ValidateInboundApiKeyAsync(string apiKey, CancellationToken cancellationToken = default);
}
