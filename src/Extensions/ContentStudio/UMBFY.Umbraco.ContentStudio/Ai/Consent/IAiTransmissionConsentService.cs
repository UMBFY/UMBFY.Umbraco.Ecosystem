namespace UMBFY.Umbraco.ContentStudio.Ai.Consent;

/// <summary>
/// Records explicit, versioned, revocable consent per connection and site. Consent is invalidated when the provider
/// identity (endpoint host/port, authentication mode), site scope, credential or policy version changes.
/// </summary>
public interface IAiTransmissionConsentService
{
    AiConsentPolicyView GetPolicy();

    Task<IReadOnlyList<AiConsentView>> ListAsync(
        Guid? connectionId,
        Guid? siteRootKey,
        CancellationToken cancellationToken = default);

    Task<AiConsentView?> GetAsync(Guid consentId, CancellationToken cancellationToken = default);

    Task<AiConsentView> GrantAsync(AiConsentGrantRequest request, Guid actorKey, CancellationToken cancellationToken = default);

    Task<AiConsentView> RevokeAsync(Guid consentId, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default);

    Task<int> InvalidateAsync(
        Guid connectionId,
        Guid? siteRootKey,
        string reason,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// True when an active consent for the site (or an installation-wide consent) matches the current policy version and
    /// the connection's endpoint host. Stale consents are invalidated as a side effect.
    /// </summary>
    Task<bool> HasValidConsentAsync(Guid connectionId, Guid siteRootKey, CancellationToken cancellationToken = default);
}
