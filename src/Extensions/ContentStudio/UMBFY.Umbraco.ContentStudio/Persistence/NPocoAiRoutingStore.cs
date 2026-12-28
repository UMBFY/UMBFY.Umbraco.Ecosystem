using System.Data.Common;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoAiRoutingStore : IAiRoutingStore
{
    private const string Defaults = ContentStudioPersistenceConstants.AiDefaultsTableName;
    private const string Connectors = ContentStudioPersistenceConstants.AiConnectorTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoAiRoutingStore(IScopeProvider scopeProvider) =>
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));

    public Task<AiDefaultsDto?> GetDefaultsAsync(Guid siteRootKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult<AiDefaultsDto?>(
            scope.Database.FirstOrDefault<AiDefaultsDto>($"SELECT * FROM {Defaults} WHERE siteRootKey = @0", siteRootKey));
    }

    public Task<bool> SaveDefaultsAsync(AiDefaultsDto defaults, int expectedRevision, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        if (expectedRevision == 0)
        {
            if (scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Defaults} WHERE siteRootKey = @0", defaults.SiteRootKey) > 0)
                return Task.FromResult(false);
            try
            {
                scope.Database.Insert(defaults);
            }
            catch (DbException) when (Exists(defaults.SiteRootKey))
            {
                // Two people saved the first choices at the same time and the other one was faster.
                return Task.FromResult(false);
            }
        }
        else if (scope.Database.Execute(
                     $"UPDATE {Defaults} SET choicesJson = @0, revision = @1, updatedUtc = @2, updatedBy = @3 WHERE siteRootKey = @4 AND revision = @5",
                     defaults.ChoicesJson, defaults.Revision, defaults.UpdatedUtc, defaults.UpdatedBy, defaults.SiteRootKey, expectedRevision) != 1)
        {
            return Task.FromResult(false);
        }

        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<IReadOnlySet<string>> ListDisabledConnectorsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult<IReadOnlySet<string>>(
            scope.Database.Fetch<string>($"SELECT providerId FROM {Connectors} WHERE enabled = @0", false)
                .ToHashSet(StringComparer.OrdinalIgnoreCase));
    }

    public Task SetConnectorAsync(AiConnectorDto connector, AiConnectionAuditDto audit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connector);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute($"DELETE FROM {Connectors} WHERE providerId = @0", connector.ProviderId);
        scope.Database.Insert(connector);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.CompletedTask;
    }

    private bool Exists(Guid siteRootKey)
    {
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Defaults} WHERE siteRootKey = @0", siteRootKey) > 0;
    }
}
