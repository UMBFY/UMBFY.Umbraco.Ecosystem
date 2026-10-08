using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;

/// <summary>Non-secret credential metadata. Never includes plaintext secrets.</summary>
public sealed class CredentialMetadata
{
    public CredentialMetadata(
        Guid environmentId,
        string credentialReference,
        AuthenticationType authenticationType,
        DateTimeOffset createdUtc,
        DateTimeOffset? lastUsedUtc,
        bool revoked,
        IReadOnlyList<string> scopes)
    {
        EnvironmentId = environmentId;
        CredentialReference = credentialReference ?? string.Empty;
        AuthenticationType = authenticationType;
        CreatedUtc = createdUtc;
        LastUsedUtc = lastUsedUtc;
        Revoked = revoked;
        Scopes = (scopes ?? Array.Empty<string>()).ToArray();
    }

    public Guid EnvironmentId { get; }
    public string CredentialReference { get; }
    public AuthenticationType AuthenticationType { get; }
    public DateTimeOffset CreatedUtc { get; }
    public DateTimeOffset? LastUsedUtc { get; }
    public bool Revoked { get; }
    public IReadOnlyList<string> Scopes { get; }
}
