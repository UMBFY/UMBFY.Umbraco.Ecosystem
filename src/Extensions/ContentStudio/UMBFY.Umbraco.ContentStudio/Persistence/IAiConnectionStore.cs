using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

/// <summary>
/// Persistence for AI connections, protected credentials, consent, connection audit and the key-ring canary.
/// Every mutating method writes its rows and its audit entry in one transaction; methods taking an expected revision
/// return <c>false</c> (nothing written) when the row changed meanwhile.
/// </summary>
public interface IAiConnectionStore
{
    Task<IReadOnlyList<AiConnectionDto>> ListConnectionsAsync(CancellationToken cancellationToken = default);

    Task<AiConnectionDto?> GetConnectionAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AiConnectionDto?> FindConnectionByNameAsync(
        Guid siteScopeKey,
        string displayName,
        CancellationToken cancellationToken = default);

    Task<AiCredentialDto?> GetCredentialForConnectionAsync(Guid connectionId, CancellationToken cancellationToken = default);

    /// <summary>Inserts the connection and, when supplied, its credential plus the audit row atomically.</summary>
    Task InsertConnectionAsync(
        AiConnectionDto connection,
        AiCredentialDto? credential,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates non-secret settings. When <paramref name="invalidateConsentReason"/> is set, every active consent for the
    /// connection is invalidated in the same transaction.
    /// </summary>
    Task<bool> UpdateConnectionAsync(
        AiConnectionDto connection,
        int expectedRevision,
        AiConnectionAuditDto audit,
        string? invalidateConsentReason,
        CancellationToken cancellationToken = default);

    /// <summary>Replaces (or creates) the connection's credential, bumps the connection revision and invalidates consent.</summary>
    Task<bool> ReplaceCredentialAsync(
        AiConnectionDto connection,
        int expectedRevision,
        AiCredentialDto credential,
        AiConnectionAuditDto audit,
        string invalidateConsentReason,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes the credential ciphertext, bumps the connection revision and invalidates consent.</summary>
    Task<bool> DeleteCredentialAsync(
        AiConnectionDto connection,
        int expectedRevision,
        AiConnectionAuditDto audit,
        string invalidateConsentReason,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes the connection with its credential and consent rows; the audit row survives.</summary>
    Task<bool> DeleteConnectionAsync(
        Guid id,
        int expectedRevision,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default);

    /// <summary>System status change (missing provider, unreadable credential). Does not bump the revision.</summary>
    Task SetConnectionStatusAsync(
        Guid id,
        string status,
        AiConnectionAuditDto? audit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AiConsentDto>> ListConsentsAsync(
        Guid? connectionId = null,
        Guid? siteRootKey = null,
        CancellationToken cancellationToken = default);

    Task<AiConsentDto?> GetConsentAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AiConsentDto?> GetActiveConsentAsync(
        Guid connectionId,
        Guid siteRootKey,
        CancellationToken cancellationToken = default);

    /// <summary>Returns <c>false</c> when an active consent already exists for the (connection, site) pair.</summary>
    Task<bool> InsertConsentAsync(
        AiConsentDto consent,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<bool> RevokeConsentAsync(
        Guid id,
        int expectedRevision,
        Guid revokedBy,
        DateTime revokedUtc,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default);

    /// <summary>Invalidates active consent rows for the connection (all sites, or one when supplied). Returns the count.</summary>
    Task<int> InvalidateConsentsAsync(
        Guid connectionId,
        Guid? siteRootKey,
        string reason,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default);

    Task AppendAuditAsync(AiConnectionAuditDto audit, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AiConnectionAuditDto>> ListAuditAsync(
        Guid? connectionId,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<int> PurgeAuditOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);

    Task<AiKeyRingCanaryDto?> GetKeyRingCanaryAsync(CancellationToken cancellationToken = default);

    /// <summary>Inserts the canary when absent. Returns the row that is stored afterwards (another node may have won).</summary>
    Task<AiKeyRingCanaryDto> EnsureKeyRingCanaryAsync(AiKeyRingCanaryDto candidate, CancellationToken cancellationToken = default);

    Task TouchKeyRingCanaryAsync(Guid id, DateTime verifiedUtc, CancellationToken cancellationToken = default);

    Task InsertOAuthTransactionAsync(AiOAuthTransactionDto transaction, CancellationToken cancellationToken = default);

    Task<AiOAuthTransactionDto?> GetOAuthTransactionByStateAsync(string state, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks <paramref name="state"/> consumed when still pending and not expired. Returns the row after consume, or
    /// <c>null</c> when absent, expired or already consumed.
    /// </summary>
    Task<AiOAuthTransactionDto?> TryConsumeOAuthTransactionAsync(
        string state,
        Guid ownerUserKey,
        Guid? siteScopeKey,
        DateTime consumedUtc,
        CancellationToken cancellationToken = default);

    Task<int> DeleteExpiredOAuthTransactionsAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);

    /// <summary>
    /// Claims an OAuth refresh lease when the credential revision and OAuth token revision match and no active lease is held.
    /// </summary>
    Task<bool> TryClaimOAuthRefreshLeaseAsync(
        Guid connectionId,
        int expectedCredentialRevision,
        int expectedOAuthTokenRevision,
        Guid leaseOwner,
        DateTime nowUtc,
        DateTime leaseUntilUtc,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears the OAuth refresh lease only when <paramref name="leaseOwner"/> still owns it.
    /// </summary>
    Task<bool> ClearOAuthRefreshLeaseAsync(
        Guid connectionId,
        Guid leaseOwner,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists a refreshed OAuth credential only while <paramref name="leaseOwner"/> holds a valid lease and the
    /// expected credential / prior token revisions still match.
    /// </summary>
    Task<bool> TryCommitOAuthCredentialUnderLeaseAsync(
        AiConnectionDto connection,
        int expectedConnectionRevision,
        AiCredentialDto credential,
        Guid leaseOwner,
        int expectedCredentialRevision,
        int expectedPriorOAuthTokenRevision,
        DateTime nowUtc,
        AiConnectionAuditDto audit,
        string invalidateConsentReason,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the credential while <paramref name="leaseOwner"/> holds a valid lease (disconnect / revoke path).
    /// </summary>
    Task<bool> TryDeleteOAuthCredentialUnderLeaseAsync(
        AiConnectionDto connection,
        int expectedConnectionRevision,
        Guid leaseOwner,
        DateTime nowUtc,
        AiConnectionAuditDto audit,
        string invalidateConsentReason,
        CancellationToken cancellationToken = default);
}
