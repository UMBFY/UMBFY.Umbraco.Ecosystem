using System.Data.Common;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoBlockSettingsStore : IBlockSettingsStore
{
    private const string Settings = ContentStudioPersistenceConstants.BlockSettingsTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoBlockSettingsStore(IScopeProvider scopeProvider) =>
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));

    public Task<IReadOnlyList<BlockSettingsDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult<IReadOnlyList<BlockSettingsDto>>(
            scope.Database.Fetch<BlockSettingsDto>($"SELECT * FROM {Settings} ORDER BY contentTypeKey"));
    }

    public Task<bool> SaveAsync(
        Guid contentTypeKey,
        BlockSettingsDto? settings,
        int expectedRevision,
        SemanticAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        if (expectedRevision == 0)
        {
            if (scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Settings} WHERE contentTypeKey = @0", contentTypeKey) > 0)
                return Task.FromResult(false);
            if (settings is null)
                return Task.FromResult(true);
            try
            {
                scope.Database.Insert(settings);
            }
            catch (DbException) when (Exists(contentTypeKey))
            {
                // Two people opened the same block for the first time and the other one was faster.
                return Task.FromResult(false);
            }
        }
        else
        {
            int changed = settings is null
                ? scope.Database.Execute($"DELETE FROM {Settings} WHERE contentTypeKey = @0 AND revision = @1", contentTypeKey, expectedRevision)
                : scope.Database.Execute(
                    $"""
                     UPDATE {Settings}
                     SET contentTypeAlias = @0, purpose = @1, purposeSetBy = @2, aiMayUse = @3, fieldsJson = @4, revision = @5, updatedUtc = @6, updatedBy = @7
                     WHERE contentTypeKey = @8 AND revision = @9
                     """,
                    settings.ContentTypeAlias, settings.Purpose, settings.PurposeSetBy, settings.AiMayUse, settings.FieldsJson,
                    settings.Revision, settings.UpdatedUtc, settings.UpdatedBy, contentTypeKey, expectedRevision);
            if (changed != 1)
                return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    private bool Exists(Guid contentTypeKey)
    {
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Settings} WHERE contentTypeKey = @0", contentTypeKey) > 0;
    }
}
