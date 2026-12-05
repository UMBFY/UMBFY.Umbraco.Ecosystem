using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

/// <summary>
/// Transactional fake of <see cref="IAiConnectionStore"/> with the same revision, unique-key and active-consent-slot
/// semantics as the NPoco store. Every mutation is applied under one lock, all or nothing.
/// </summary>
internal sealed class InMemoryAiConnectionStore : IAiConnectionStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, AiConnectionDto> _connections = [];
    private readonly Dictionary<Guid, AiCredentialDto> _credentials = [];
    private readonly Dictionary<Guid, AiConsentDto> _consents = [];
    private readonly List<AiConnectionAuditDto> _audit = [];
    private AiKeyRingCanaryDto? _canary;
    private readonly Dictionary<string, AiOAuthTransactionDto> _oauthByState = [];

    public IReadOnlyList<AiConnectionAuditDto> AuditTrail
    {
        get
        {
            lock (_gate)
                return _audit.Select(Clone).ToArray();
        }
    }

    public IReadOnlyList<AiCredentialDto> Credentials
    {
        get
        {
            lock (_gate)
                return _credentials.Values.Select(Clone).ToArray();
        }
    }

    public AiKeyRingCanaryDto? Canary
    {
        get
        {
            lock (_gate)
                return _canary is null ? null : Clone(_canary);
        }
        set
        {
            lock (_gate)
                _canary = value;
        }
    }

    public void TamperCredentialPayload(Guid connectionId, string payload)
    {
        lock (_gate)
        {
            AiCredentialDto credential = _credentials.Values.Single(c => c.ConnectionId == connectionId);
            credential.ProtectedPayload = payload;
        }
    }

    public Task<IReadOnlyList<AiConnectionDto>> ListConnectionsAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<AiConnectionDto>>(
                _connections.Values.OrderBy(c => c.DisplayName, StringComparer.Ordinal).Select(Clone).ToArray());
        }
    }

    public Task<AiConnectionDto?> GetConnectionAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_connections.TryGetValue(id, out AiConnectionDto? row) ? Clone(row) : null);
    }

    public Task<AiConnectionDto?> FindConnectionByNameAsync(
        Guid siteScopeKey,
        string displayName,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            AiConnectionDto? row = _connections.Values.FirstOrDefault(c =>
                c.SiteScopeKey == siteScopeKey && string.Equals(c.DisplayName, displayName, StringComparison.OrdinalIgnoreCase));
            return Task.FromResult(row is null ? null : Clone(row));
        }
    }

    public Task<AiCredentialDto?> GetCredentialForConnectionAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            AiCredentialDto? row = _credentials.Values.FirstOrDefault(c => c.ConnectionId == connectionId);
            return Task.FromResult(row is null ? null : Clone(row));
        }
    }

    public Task InsertConnectionAsync(
        AiConnectionDto connection,
        AiCredentialDto? credential,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_connections.ContainsKey(connection.Id)
                || _connections.Values.Any(c => c.SiteScopeKey == connection.SiteScopeKey
                    && string.Equals(c.DisplayName, connection.DisplayName, StringComparison.OrdinalIgnoreCase)))
            {
                throw new FakeDbException("Unique constraint violated.");
            }

            _connections[connection.Id] = Clone(connection);
            if (credential is not null)
                _credentials[credential.Id] = Clone(credential);
            _audit.Add(Clone(audit));
        }

        return Task.CompletedTask;
    }

    public Task<bool> UpdateConnectionAsync(
        AiConnectionDto connection,
        int expectedRevision,
        AiConnectionAuditDto audit,
        string? invalidateConsentReason,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!TryUpdateConnection(connection, expectedRevision))
                return Task.FromResult(false);
            if (invalidateConsentReason is not null)
                InvalidateActive(connection.Id, null, invalidateConsentReason, connection.UpdatedBy, connection.UpdatedUtc);
            _audit.Add(Clone(audit));
            return Task.FromResult(true);
        }
    }

    public Task<bool> ReplaceCredentialAsync(
        AiConnectionDto connection,
        int expectedRevision,
        AiCredentialDto credential,
        AiConnectionAuditDto audit,
        string invalidateConsentReason,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            connection.CredentialId = credential.Id;
            if (!TryUpdateConnection(connection, expectedRevision))
                return Task.FromResult(false);
            foreach (Guid id in _credentials.Values.Where(c => c.ConnectionId == connection.Id).Select(c => c.Id).ToArray())
                _credentials.Remove(id);
            _credentials[credential.Id] = Clone(credential);
            InvalidateActive(connection.Id, null, invalidateConsentReason, connection.UpdatedBy, connection.UpdatedUtc);
            _audit.Add(Clone(audit));
            return Task.FromResult(true);
        }
    }

    public Task<bool> DeleteCredentialAsync(
        AiConnectionDto connection,
        int expectedRevision,
        AiConnectionAuditDto audit,
        string invalidateConsentReason,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            connection.CredentialId = null;
            if (!TryUpdateConnection(connection, expectedRevision))
                return Task.FromResult(false);
            foreach (Guid id in _credentials.Values.Where(c => c.ConnectionId == connection.Id).Select(c => c.Id).ToArray())
                _credentials.Remove(id);
            InvalidateActive(connection.Id, null, invalidateConsentReason, connection.UpdatedBy, connection.UpdatedUtc);
            _audit.Add(Clone(audit));
            return Task.FromResult(true);
        }
    }

    public Task<bool> DeleteConnectionAsync(
        Guid id,
        int expectedRevision,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_connections.TryGetValue(id, out AiConnectionDto? existing) || existing.Revision != expectedRevision)
                return Task.FromResult(false);
            foreach (Guid c in _credentials.Values.Where(c => c.ConnectionId == id).Select(c => c.Id).ToArray())
                _credentials.Remove(c);
            foreach (Guid c in _consents.Values.Where(c => c.ConnectionId == id).Select(c => c.Id).ToArray())
                _consents.Remove(c);
            _connections.Remove(id);
            _audit.Add(Clone(audit));
            return Task.FromResult(true);
        }
    }

    public Task SetConnectionStatusAsync(
        Guid id,
        string status,
        AiConnectionAuditDto? audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_connections.TryGetValue(id, out AiConnectionDto? existing))
                existing.Status = status;
            if (audit is not null)
                _audit.Add(Clone(audit));
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AiConsentDto>> ListConsentsAsync(
        Guid? connectionId = null,
        Guid? siteRootKey = null,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IEnumerable<AiConsentDto> rows = _consents.Values;
            if (connectionId is Guid connection)
                rows = rows.Where(c => c.ConnectionId == connection);
            if (siteRootKey is Guid site)
                rows = rows.Where(c => c.SiteRootKey == site);
            return Task.FromResult<IReadOnlyList<AiConsentDto>>(
                rows.OrderByDescending(c => c.AcknowledgedUtc).Select(Clone).ToArray());
        }
    }

    public Task<AiConsentDto?> GetConsentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_consents.TryGetValue(id, out AiConsentDto? row) ? Clone(row) : null);
    }

    public Task<AiConsentDto?> GetActiveConsentAsync(
        Guid connectionId,
        Guid siteRootKey,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            AiConsentDto? row = _consents.Values.FirstOrDefault(c => c.ConnectionId == connectionId
                && c.SiteRootKey == siteRootKey
                && c.ActiveSlot == ContentStudioPersistenceConstants.ActiveConsentSlot);
            return Task.FromResult(row is null ? null : Clone(row));
        }
    }

    public Task<bool> InsertConsentAsync(
        AiConsentDto consent,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_connections.ContainsKey(consent.ConnectionId))
                throw new FakeDbException("Foreign key violated.");
            if (_consents.Values.Any(c => c.ConnectionId == consent.ConnectionId
                    && c.SiteRootKey == consent.SiteRootKey
                    && c.ActiveSlot == consent.ActiveSlot))
            {
                return Task.FromResult(false);
            }

            _consents[consent.Id] = Clone(consent);
            _audit.Add(Clone(audit));
            return Task.FromResult(true);
        }
    }

    public Task<bool> RevokeConsentAsync(
        Guid id,
        int expectedRevision,
        Guid revokedBy,
        DateTime revokedUtc,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_consents.TryGetValue(id, out AiConsentDto? row)
                || row.Revision != expectedRevision
                || row.ActiveSlot != ContentStudioPersistenceConstants.ActiveConsentSlot)
            {
                return Task.FromResult(false);
            }

            row.Revoked = true;
            row.RevokedBy = revokedBy;
            row.RevokedUtc = revokedUtc;
            row.ActiveSlot = row.Id;
            row.Revision++;
            _audit.Add(Clone(audit));
            return Task.FromResult(true);
        }
    }

    public Task<int> InvalidateConsentsAsync(
        Guid connectionId,
        Guid? siteRootKey,
        string reason,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            int affected = InvalidateActive(connectionId, siteRootKey, reason, audit.ActorKey, audit.OccurredUtc);
            if (affected > 0)
                _audit.Add(Clone(audit));
            return Task.FromResult(affected);
        }
    }

    public Task AppendAuditAsync(AiConnectionAuditDto audit, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            _audit.Add(Clone(audit));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AiConnectionAuditDto>> ListAuditAsync(
        Guid? connectionId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IEnumerable<AiConnectionAuditDto> rows = _audit;
            if (connectionId is Guid connection)
                rows = rows.Where(a => a.ConnectionId == connection);
            return Task.FromResult<IReadOnlyList<AiConnectionAuditDto>>(rows
                .OrderByDescending(a => a.OccurredUtc)
                .ThenBy(a => a.Id)
                .Skip(skip)
                .Take(take)
                .Select(Clone)
                .ToArray());
        }
    }

    public Task<int> PurgeAuditOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_audit.RemoveAll(a => a.OccurredUtc < cutoffUtc));
    }

    public Task<AiKeyRingCanaryDto?> GetKeyRingCanaryAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_canary is null ? null : Clone(_canary));
    }

    public Task<AiKeyRingCanaryDto> EnsureKeyRingCanaryAsync(AiKeyRingCanaryDto candidate, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _canary ??= Clone(candidate);
            return Task.FromResult(Clone(_canary));
        }
    }

    public Task TouchKeyRingCanaryAsync(Guid id, DateTime verifiedUtc, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (_canary is not null && _canary.Id == id)
                _canary.VerifiedUtc = verifiedUtc;
        }

        return Task.CompletedTask;
    }

    public Task InsertOAuthTransactionAsync(AiOAuthTransactionDto transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        lock (_gate)
        {
            if (_oauthByState.ContainsKey(transaction.State))
                throw new FakeDbException("Unique constraint violated.");
            _oauthByState[transaction.State] = Clone(transaction);
        }

        return Task.CompletedTask;
    }

    public Task<AiOAuthTransactionDto?> GetOAuthTransactionByStateAsync(string state, CancellationToken cancellationToken = default)
    {
        lock (_gate)
            return Task.FromResult(_oauthByState.TryGetValue(state, out AiOAuthTransactionDto? row) ? Clone(row) : null);
    }

    public Task<AiOAuthTransactionDto?> TryConsumeOAuthTransactionAsync(
        string state,
        Guid ownerUserKey,
        Guid? siteScopeKey,
        DateTime consumedUtc,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_oauthByState.TryGetValue(state, out AiOAuthTransactionDto? row)
                || row.ConsumedUtc is not null
                || row.ExpiresUtc <= consumedUtc
                || row.OwnerUserKey != ownerUserKey
                || (siteScopeKey is Guid site && row.SiteScopeKey != site))
            {
                return Task.FromResult<AiOAuthTransactionDto?>(null);
            }

            row.ConsumedUtc = consumedUtc;
            return Task.FromResult<AiOAuthTransactionDto?>(Clone(row));
        }
    }

    public Task<bool> TryClaimOAuthRefreshLeaseAsync(
        Guid connectionId,
        int expectedCredentialRevision,
        int expectedOAuthTokenRevision,
        Guid leaseOwner,
        DateTime nowUtc,
        DateTime leaseUntilUtc,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            AiCredentialDto? credential = _credentials.Values.FirstOrDefault(c => c.ConnectionId == connectionId);
            if (credential is null)
                return Task.FromResult(false);

            bool leaseFree = credential.RefreshLeaseExpiresUtc <= nowUtc
                || credential.RefreshLeaseExpiresUtc == ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
            if (credential.Revision != expectedCredentialRevision
                || credential.OAuthTokenRevision != expectedOAuthTokenRevision
                || !leaseFree)
            {
                return Task.FromResult(false);
            }

            credential.RefreshLeaseExpiresUtc = leaseUntilUtc;
            credential.RefreshLeaseOwner = leaseOwner;
            return Task.FromResult(true);
        }
    }

    public Task<bool> ClearOAuthRefreshLeaseAsync(
        Guid connectionId,
        Guid leaseOwner,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            AiCredentialDto? credential = _credentials.Values.FirstOrDefault(c => c.ConnectionId == connectionId);
            if (credential is null || credential.RefreshLeaseOwner != leaseOwner)
                return Task.FromResult(false);

            credential.RefreshLeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
            credential.RefreshLeaseOwner = Guid.Empty;
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryCommitOAuthCredentialUnderLeaseAsync(
        AiConnectionDto connection,
        int expectedConnectionRevision,
        AiCredentialDto credential,
        Guid leaseOwner,
        int expectedCredentialRevision,
        int expectedPriorOAuthTokenRevision,
        DateTime nowUtc,
        AiConnectionAuditDto audit,
        string invalidateConsentReason,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            AiCredentialDto? existing = _credentials.Values.FirstOrDefault(c => c.ConnectionId == connection.Id);
            if (existing is null
                || existing.Revision != expectedCredentialRevision
                || existing.OAuthTokenRevision != expectedPriorOAuthTokenRevision
                || existing.RefreshLeaseOwner != leaseOwner
                || existing.RefreshLeaseExpiresUtc <= nowUtc)
            {
                return Task.FromResult(false);
            }

            connection.CredentialId = credential.Id;
            if (!TryUpdateConnection(connection, expectedConnectionRevision))
                return Task.FromResult(false);

            foreach (Guid id in _credentials.Values.Where(c => c.ConnectionId == connection.Id).Select(c => c.Id).ToArray())
                _credentials.Remove(id);

            credential.RefreshLeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
            credential.RefreshLeaseOwner = Guid.Empty;
            _credentials[credential.Id] = Clone(credential);
            InvalidateActive(connection.Id, null, invalidateConsentReason, connection.UpdatedBy, connection.UpdatedUtc);
            _audit.Add(Clone(audit));
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryDeleteOAuthCredentialUnderLeaseAsync(
        AiConnectionDto connection,
        int expectedConnectionRevision,
        Guid leaseOwner,
        DateTime nowUtc,
        AiConnectionAuditDto audit,
        string invalidateConsentReason,
        CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            AiCredentialDto? existing = _credentials.Values.FirstOrDefault(c => c.ConnectionId == connection.Id);
            if (existing is null
                || existing.RefreshLeaseOwner != leaseOwner
                || existing.RefreshLeaseExpiresUtc <= nowUtc)
            {
                return Task.FromResult(false);
            }

            connection.CredentialId = null;
            if (!TryUpdateConnection(connection, expectedConnectionRevision))
                return Task.FromResult(false);

            foreach (Guid id in _credentials.Values.Where(c => c.ConnectionId == connection.Id).Select(c => c.Id).ToArray())
                _credentials.Remove(id);
            InvalidateActive(connection.Id, null, invalidateConsentReason, connection.UpdatedBy, connection.UpdatedUtc);
            _audit.Add(Clone(audit));
            return Task.FromResult(true);
        }
    }

    public void ForceOAuthRefreshLease(Guid connectionId, Guid leaseOwner, DateTime leaseUntilUtc)
    {
        lock (_gate)
        {
            AiCredentialDto? credential = _credentials.Values.FirstOrDefault(c => c.ConnectionId == connectionId)
                ?? throw new InvalidOperationException("Credential missing.");
            credential.RefreshLeaseOwner = leaseOwner;
            credential.RefreshLeaseExpiresUtc = leaseUntilUtc;
        }
    }

    public (Guid Owner, DateTime ExpiresUtc)? PeekOAuthRefreshLease(Guid connectionId)
    {
        lock (_gate)
        {
            AiCredentialDto? credential = _credentials.Values.FirstOrDefault(c => c.ConnectionId == connectionId);
            return credential is null ? null : (credential.RefreshLeaseOwner, credential.RefreshLeaseExpiresUtc);
        }
    }

    public void ForceExpireOAuthTransaction(string state)
    {
        lock (_gate)
        {
            if (_oauthByState.TryGetValue(state, out AiOAuthTransactionDto? row))
                row.ExpiresUtc = DateTime.UtcNow.AddMinutes(-5);
        }
    }

    public Task<int> DeleteExpiredOAuthTransactionsAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            string[] remove = _oauthByState.Where(p => p.Value.ExpiresUtc < cutoffUtc).Select(p => p.Key).ToArray();
            foreach (string key in remove)
                _oauthByState.Remove(key);
            return Task.FromResult(remove.Length);
        }
    }

    private bool TryUpdateConnection(AiConnectionDto connection, int expectedRevision)
    {
        if (!_connections.TryGetValue(connection.Id, out AiConnectionDto? existing) || existing.Revision != expectedRevision)
            return false;
        if (_connections.Values.Any(c => c.Id != connection.Id
                && c.SiteScopeKey == connection.SiteScopeKey
                && string.Equals(c.DisplayName, connection.DisplayName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new FakeDbException("Unique constraint violated.");
        }

        _connections[connection.Id] = Clone(connection);
        return true;
    }

    private int InvalidateActive(Guid connectionId, Guid? siteRootKey, string reason, Guid actorKey, DateTime utc)
    {
        int affected = 0;
        foreach (AiConsentDto row in _consents.Values.Where(c => c.ConnectionId == connectionId
                     && c.ActiveSlot == ContentStudioPersistenceConstants.ActiveConsentSlot
                     && (siteRootKey is null || c.SiteRootKey == siteRootKey)))
        {
            row.ActiveSlot = row.Id;
            row.InvalidatedReason = reason;
            row.RevokedBy = actorKey;
            row.RevokedUtc = utc;
            row.Revision++;
            affected++;
        }

        return affected;
    }

    private static T Clone<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
}
