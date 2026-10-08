namespace UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;

/// <summary>
/// One-time plaintext secret returned only from rotate/generate responses.
/// Never persisted or returned from GET metadata endpoints.
/// </summary>
public sealed class CredentialRotationResult
{
    public CredentialRotationResult(
        string plaintextSecret,
        string credentialReference,
        IReadOnlyList<string> scopes,
        DateTimeOffset createdUtc)
    {
        PlaintextSecret = plaintextSecret ?? throw new ArgumentNullException(nameof(plaintextSecret));
        CredentialReference = credentialReference ?? throw new ArgumentNullException(nameof(credentialReference));
        Scopes = (scopes ?? Array.Empty<string>()).ToArray();
        CreatedUtc = createdUtc;
    }

    public string PlaintextSecret { get; }
    public string CredentialReference { get; }
    public IReadOnlyList<string> Scopes { get; }
    public DateTimeOffset CreatedUtc { get; }
}
