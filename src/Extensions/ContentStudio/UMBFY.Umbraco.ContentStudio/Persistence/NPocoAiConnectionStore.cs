using System.Data.Common;
using NPoco;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoAiConnectionStore : IAiConnectionStore
{
    private const string Connections = ContentStudioPersistenceConstants.AiConnectionTableName;
    private const string Credentials = ContentStudioPersistenceConstants.AiCredentialTableName;
    private const string Consents = ContentStudioPersistenceConstants.AiConsentTableName;
    private const string Audit = ContentStudioPersistenceConstants.AiConnectionAuditTableName;
    private const string Canary = ContentStudioPersistenceConstants.AiKeyRingCanaryTableName;
    private const string OAuthTransactions = ContentStudioPersistenceConstants.AiOAuthTransactionTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoAiConnectionStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));
    }

    public Task<IReadOnlyList<AiConnectionDto>> ListConnectionsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<AiConnectionDto> rows = scope.Database.Fetch<AiConnectionDto>(
            $"SELECT * FROM {Connections} ORDER BY displayName ASC");
        return Task.FromResult<IReadOnlyList<AiConnectionDto>>(rows);
    }

    public Task<AiConnectionDto?> GetConnectionAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.SingleOrDefaultById<AiConnectionDto>(id));
    }

    public Task<AiConnectionDto?> FindConnectionByNameAsync(
        Guid siteScopeKey,
        string displayName,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<AiConnectionDto>(
            $"SELECT * FROM {Connections} WHERE siteScopeKey = @0 AND displayName = @1",
            siteScopeKey,
            displayName));
    }

    public Task<AiCredentialDto?> GetCredentialForConnectionAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<AiCredentialDto>(
            $"SELECT * FROM {Credentials} WHERE connectionId = @0",
            connectionId));
    }

    public Task InsertConnectionAsync(
        AiConnectionDto connection,
        AiCredentialDto? credential,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(connection);
        if (credential is not null)
            scope.Database.Insert(credential);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<bool> UpdateConnectionAsync(
        AiConnectionDto connection,
        int expectedRevision,
        AiConnectionAuditDto audit,
        string? invalidateConsentReason,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        if (!UpdateConnectionRow(scope.Database, connection, expectedRevision))
            return Task.FromResult(false);

        if (invalidateConsentReason is not null)
            InvalidateActiveConsents(scope.Database, connection.Id, null, invalidateConsentReason, connection.UpdatedBy, connection.UpdatedUtc);

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> ReplaceCredentialAsync(
        AiConnectionDto connection,
        int expectedRevision,
        AiCredentialDto credential,
        AiConnectionAuditDto audit,
        string invalidateConsentReason,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(credential);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute($"DELETE FROM {Credentials} WHERE connectionId = @0", connection.Id);
        scope.Database.Insert(credential);
        connection.CredentialId = credential.Id;
        if (!UpdateConnectionRow(scope.Database, connection, expectedRevision))
            return Task.FromResult(false);

        InvalidateActiveConsents(scope.Database, connection.Id, null, invalidateConsentReason, connection.UpdatedBy, connection.UpdatedUtc);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> DeleteCredentialAsync(
        AiConnectionDto connection,
        int expectedRevision,
        AiConnectionAuditDto audit,
        string invalidateConsentReason,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        connection.CredentialId = null;
        if (!UpdateConnectionRow(scope.Database, connection, expectedRevision))
            return Task.FromResult(false);

        scope.Database.Execute($"DELETE FROM {Credentials} WHERE connectionId = @0", connection.Id);
        InvalidateActiveConsents(scope.Database, connection.Id, null, invalidateConsentReason, connection.UpdatedBy, connection.UpdatedUtc);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> DeleteConnectionAsync(
        Guid id,
        int expectedRevision,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int current = scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM {Connections} WHERE id = @0 AND revision = @1",
            id,
            expectedRevision);
        if (current != 1)
            return Task.FromResult(false);

        scope.Database.Execute($"DELETE FROM {Credentials} WHERE connectionId = @0", id);
        scope.Database.Execute($"DELETE FROM {Consents} WHERE connectionId = @0", id);
        scope.Database.Execute($"DELETE FROM {Connections} WHERE id = @0 AND revision = @1", id, expectedRevision);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task SetConnectionStatusAsync(
        Guid id,
        string status,
        AiConnectionAuditDto? audit,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute($"UPDATE {Connections} SET status = @0 WHERE id = @1", status, id);
        if (audit is not null)
            scope.Database.Insert(audit);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AiConsentDto>> ListConsentsAsync(
        Guid? connectionId = null,
        Guid? siteRootKey = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        Sql sql = new Sql($"SELECT * FROM {Consents} WHERE 1=1");
        if (connectionId is Guid connection)
            sql = sql.Append(" AND connectionId = @0", connection);
        if (siteRootKey is Guid site)
            sql = sql.Append(" AND siteRootKey = @0", site);
        sql = sql.Append(" ORDER BY acknowledgedUtc DESC");
        return Task.FromResult<IReadOnlyList<AiConsentDto>>(scope.Database.Fetch<AiConsentDto>(sql));
    }

    public Task<AiConsentDto?> GetConsentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.SingleOrDefaultById<AiConsentDto>(id));
    }

    public Task<AiConsentDto?> GetActiveConsentAsync(
        Guid connectionId,
        Guid siteRootKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<AiConsentDto>(
            $"SELECT * FROM {Consents} WHERE connectionId = @0 AND siteRootKey = @1 AND activeSlot = @2",
            connectionId,
            siteRootKey,
            ContentStudioPersistenceConstants.ActiveConsentSlot));
    }

    public Task<bool> InsertConsentAsync(
        AiConsentDto consent,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consent);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using IScope scope = _scopeProvider.CreateWriteScope();
            int active = scope.Database.ExecuteScalar<int>(
                $"SELECT COUNT(*) FROM {Consents} WHERE connectionId = @0 AND siteRootKey = @1 AND activeSlot = @2",
                consent.ConnectionId,
                consent.SiteRootKey,
                ContentStudioPersistenceConstants.ActiveConsentSlot);
            if (active > 0)
                return Task.FromResult(false);

            consent.ActiveSlot = ContentStudioPersistenceConstants.ActiveConsentSlot;
            scope.Database.Insert(consent);
            scope.Database.Insert(audit);
            scope.Complete();
            return Task.FromResult(true);
        }
        catch (DbException)
        {
            // A concurrent grant won the unique (connectionId, siteRootKey, activeSlot) key.
            return Task.FromResult(false);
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
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $@"UPDATE {Consents}
SET revoked = @0, revokedBy = @1, revokedUtc = @2, activeSlot = id, revision = revision + 1
WHERE id = @3 AND revision = @4 AND activeSlot = @5",
            true,
            revokedBy,
            revokedUtc,
            id,
            expectedRevision,
            ContentStudioPersistenceConstants.ActiveConsentSlot);
        if (affected != 1)
            return Task.FromResult(false);

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<int> InvalidateConsentsAsync(
        Guid connectionId,
        Guid? siteRootKey,
        string reason,
        AiConnectionAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = InvalidateActiveConsents(scope.Database, connectionId, siteRootKey, reason, audit.ActorKey, audit.OccurredUtc);
        if (affected > 0)
            scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(affected);
    }

    public Task AppendAuditAsync(AiConnectionAuditDto audit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AiConnectionAuditDto>> ListAuditAsync(
        Guid? connectionId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        Sql sql = new Sql($"SELECT * FROM {Audit} WHERE 1=1");
        if (connectionId is Guid connection)
            sql = sql.Append(" AND connectionId = @0", connection);
        sql = sql.Append(" ORDER BY occurredUtc DESC, id ASC");
        List<AiConnectionAuditDto> rows = scope.Database.SkipTake<AiConnectionAuditDto>(skip, take, sql);
        return Task.FromResult<IReadOnlyList<AiConnectionAuditDto>>(rows);
    }

    public Task<int> PurgeAuditOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute($"DELETE FROM {Audit} WHERE occurredUtc < @0", cutoffUtc);
        scope.Complete();
        return Task.FromResult(affected);
    }

    public Task<AiKeyRingCanaryDto?> GetKeyRingCanaryAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<AiKeyRingCanaryDto>($"SELECT * FROM {Canary}"));
    }

    public Task<AiKeyRingCanaryDto> EnsureKeyRingCanaryAsync(AiKeyRingCanaryDto candidate, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using IScope scope = _scopeProvider.CreateWriteScope();
            AiKeyRingCanaryDto? existing = scope.Database.FirstOrDefault<AiKeyRingCanaryDto>($"SELECT * FROM {Canary}");
            if (existing is not null)
            {
                scope.Complete();
                return Task.FromResult(existing);
            }

            scope.Database.Insert(candidate);
            scope.Complete();
            return Task.FromResult(candidate);
        }
        catch (DbException)
        {
            // Another node inserted the canary first; theirs is authoritative.
            using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
            return Task.FromResult(scope.Database.FirstOrDefault<AiKeyRingCanaryDto>($"SELECT * FROM {Canary}") ?? candidate);
        }
    }

    public Task TouchKeyRingCanaryAsync(Guid id, DateTime verifiedUtc, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute($"UPDATE {Canary} SET verifiedUtc = @0 WHERE id = @1", verifiedUtc, id);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task InsertOAuthTransactionAsync(AiOAuthTransactionDto transaction, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(transaction);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<AiOAuthTransactionDto?> GetOAuthTransactionByStateAsync(string state, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.FirstOrDefault<AiOAuthTransactionDto>(
            $"SELECT * FROM {OAuthTransactions} WHERE state = @0",
            state));
    }

    public Task<AiOAuthTransactionDto?> TryConsumeOAuthTransactionAsync(
        string state,
        Guid ownerUserKey,
        Guid? siteScopeKey,
        DateTime consumedUtc,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        string sql = siteScopeKey is Guid site
            ? $@"UPDATE {OAuthTransactions}
SET consumedUtc = @0
WHERE state = @1 AND ownerUserKey = @2 AND siteScopeKey = @3 AND consumedUtc IS NULL AND expiresUtc > @0"
            : $@"UPDATE {OAuthTransactions}
SET consumedUtc = @0
WHERE state = @1 AND ownerUserKey = @2 AND consumedUtc IS NULL AND expiresUtc > @0";
        int updated = siteScopeKey is Guid scopedSite
            ? scope.Database.Execute(sql, consumedUtc, state, ownerUserKey, scopedSite)
            : scope.Database.Execute(sql, consumedUtc, state, ownerUserKey);
        AiOAuthTransactionDto? row = updated == 1
            ? scope.Database.FirstOrDefault<AiOAuthTransactionDto>($"SELECT * FROM {OAuthTransactions} WHERE state = @0", state)
            : null;
        scope.Complete();
        return Task.FromResult(row);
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
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        DateTime noLease = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
        int updated = scope.Database.Execute(
            $@"UPDATE {Credentials}
SET refreshLeaseExpiresUtc = @0, refreshLeaseOwner = @1
WHERE connectionId = @2 AND revision = @3 AND oauthTokenRevision = @4
AND (refreshLeaseExpiresUtc <= @5 OR refreshLeaseExpiresUtc = @6)",
            leaseUntilUtc,
            leaseOwner,
            connectionId,
            expectedCredentialRevision,
            expectedOAuthTokenRevision,
            nowUtc,
            noLease);
        scope.Complete();
        return Task.FromResult(updated == 1);
    }

    public Task<bool> ClearOAuthRefreshLeaseAsync(
        Guid connectionId,
        Guid leaseOwner,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int updated = scope.Database.Execute(
            $@"UPDATE {Credentials}
SET refreshLeaseExpiresUtc = @0, refreshLeaseOwner = @1
WHERE connectionId = @2 AND refreshLeaseOwner = @3",
            ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            Guid.Empty,
            connectionId,
            leaseOwner);
        scope.Complete();
        return Task.FromResult(updated == 1);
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
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(credential);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int leased = scope.Database.Execute(
            $@"UPDATE {Credentials}
SET revision = revision
WHERE connectionId = @0 AND revision = @1 AND oauthTokenRevision = @2
AND refreshLeaseOwner = @3 AND refreshLeaseExpiresUtc > @4",
            connection.Id,
            expectedCredentialRevision,
            expectedPriorOAuthTokenRevision,
            leaseOwner,
            nowUtc);
        if (leased != 1)
            return Task.FromResult(false);

        scope.Database.Execute($"DELETE FROM {Credentials} WHERE connectionId = @0", connection.Id);
        credential.RefreshLeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
        credential.RefreshLeaseOwner = Guid.Empty;
        scope.Database.Insert(credential);
        connection.CredentialId = credential.Id;
        if (!UpdateConnectionRow(scope.Database, connection, expectedConnectionRevision))
            return Task.FromResult(false);

        InvalidateActiveConsents(scope.Database, connection.Id, null, invalidateConsentReason, connection.UpdatedBy, connection.UpdatedUtc);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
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
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        using IScope scope = _scopeProvider.CreateWriteScope();
        int leased = scope.Database.Execute(
            $@"UPDATE {Credentials}
SET revision = revision
WHERE connectionId = @0 AND refreshLeaseOwner = @1 AND refreshLeaseExpiresUtc > @2",
            connection.Id,
            leaseOwner,
            nowUtc);
        if (leased != 1)
            return Task.FromResult(false);

        connection.CredentialId = null;
        if (!UpdateConnectionRow(scope.Database, connection, expectedConnectionRevision))
            return Task.FromResult(false);

        scope.Database.Execute($"DELETE FROM {Credentials} WHERE connectionId = @0", connection.Id);
        InvalidateActiveConsents(scope.Database, connection.Id, null, invalidateConsentReason, connection.UpdatedBy, connection.UpdatedUtc);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<int> DeleteExpiredOAuthTransactionsAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int deleted = scope.Database.Execute($"DELETE FROM {OAuthTransactions} WHERE expiresUtc < @0", cutoffUtc);
        scope.Complete();
        return Task.FromResult(deleted);
    }

    private static bool UpdateConnectionRow(IUmbracoDatabase database, AiConnectionDto dto, int expectedRevision) =>
        database.Execute(
            $@"UPDATE {Connections}
SET siteScopeKey = @0, ownerUserKey = @1, providerId = @2, displayName = @3, enabled = @4, endpointHost = @5, endpointBaseUrl = @6,
    modelId = @7, authenticationMode = @8, settingsJson = @9, credentialId = @10, providerIdentityFingerprint = @11,
    status = @12, revision = @13, updatedUtc = @14, updatedBy = @15, allowedModelsJson = @16
WHERE id = @17 AND revision = @18",
            dto.SiteScopeKey,
            dto.OwnerUserKey,
            dto.ProviderId,
            dto.DisplayName,
            dto.Enabled,
            dto.EndpointHost,
            dto.EndpointBaseUrl,
            dto.ModelId,
            dto.AuthenticationMode,
            dto.SettingsJson,
            (object?)dto.CredentialId ?? DBNull.Value,
            dto.ProviderIdentityFingerprint,
            dto.Status,
            dto.Revision,
            dto.UpdatedUtc,
            dto.UpdatedBy,
            (object?)dto.AllowedModelsJson ?? DBNull.Value,
            dto.Id,
            expectedRevision) == 1;

    private static int InvalidateActiveConsents(
        IUmbracoDatabase database,
        Guid connectionId,
        Guid? siteRootKey,
        string reason,
        Guid actorKey,
        DateTime utc)
    {
        // activeSlot moves to the row's own id so a fresh consent can take the active slot later.
        Sql sql = new Sql(
            $@"UPDATE {Consents}
SET activeSlot = id, invalidatedReason = @0, revokedBy = @1, revokedUtc = @2, revision = revision + 1
WHERE connectionId = @3 AND activeSlot = @4",
            Truncate(reason, 128),
            actorKey,
            utc,
            connectionId,
            ContentStudioPersistenceConstants.ActiveConsentSlot);
        if (siteRootKey is Guid site)
            sql = sql.Append(" AND siteRootKey = @0", site);
        return database.Execute(sql);
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
