using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai.Credentials;

/// <summary>
/// Protects typed credential material with ASP.NET Core Data Protection. Plaintext exists only in memory for one call.
/// Failures throw <see cref="AiCredentialProtectionException"/> with a redacted message; callers fail closed.
/// </summary>
public interface IAiCredentialProtector
{
    ProtectedAiCredential Protect(Guid credentialId, AiCredentialMaterial material);

    AiCredentialMaterial Unprotect(Guid credentialId, string protectedPayload);

    /// <summary>Best-effort, non-secret identifier of the key that protected <paramref name="protectedPayload"/>.</summary>
    string ComputeKeyRingFingerprint(string protectedPayload);
}

public sealed record ProtectedAiCredential(
    string ProtectedPayload,
    string ProtectionPurpose,
    string KeyRingFingerprint,
    string MaterialKind)
{
    /// <inheritdoc />
    public override string ToString() =>
        $"ProtectedAiCredential(MaterialKind={MaterialKind}, KeyRingFingerprint={KeyRingFingerprint}, ProtectedPayload=redacted)";
}

/// <summary>Credential protect/unprotect failure. Never carries plaintext, ciphertext or inner exception text.</summary>
public sealed class AiCredentialProtectionException : Exception
{
    public AiCredentialProtectionException(string message)
        : base(message)
    {
    }
}
