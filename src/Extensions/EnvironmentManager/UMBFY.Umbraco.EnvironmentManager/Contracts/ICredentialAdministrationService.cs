using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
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
    /// Generates this site's inbound key for <paramref name="access"/>, replacing the previous one.
    /// The plaintext is returned once.
    /// </summary>
    Task<CredentialRotationResult> GenerateLocalRemoteApiKeyAsync(
        InboundAccess access,
        string actor,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Which stored inbound key this is. Says nothing about whether the site accepts deployments; use
    /// <see cref="Services.InboundAccessResolver"/> to authorise a request.
    /// </summary>
    Task<InboundAccess> MatchInboundApiKeyAsync(string apiKey, CancellationToken cancellationToken = default);
}
