namespace UMBFY.Umbraco.ContentStudio.Ai.Credentials;

/// <summary>
/// Gate in front of every credential write or read: requires the operator attestation
/// (<see cref="ContentStudioAiOptions.DurableKeyRingAttested"/>) and a successful canary round-trip on this node.
/// </summary>
public interface IAiKeyRingHealthService
{
    Task<AiKeyRingHealth> CheckAsync(CancellationToken cancellationToken = default);

    /// <summary>Throws <see cref="AiKeyRingUnavailableException"/> unless credentials may be stored or used.</summary>
    Task EnsureCredentialOperationsAllowedAsync(CancellationToken cancellationToken = default);
}

public enum AiKeyRingState
{
    NotAttested = 0,
    Healthy = 1,
    CanaryUnreadable = 2,
    Unavailable = 3,
}

public sealed record AiKeyRingHealth(
    AiKeyRingState State,
    string Message,
    string? KeyRingFingerprint,
    DateTimeOffset CheckedUtc)
{
    public bool CredentialOperationsAllowed => State == AiKeyRingState.Healthy;
}

public sealed class AiKeyRingUnavailableException : Exception
{
    public AiKeyRingUnavailableException(AiKeyRingState state, string message)
        : base(message)
    {
        State = state;
    }

    public AiKeyRingState State { get; }
}
