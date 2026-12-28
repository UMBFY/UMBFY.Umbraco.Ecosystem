using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

public interface IStarterKitSchemaFolderInstaller
{
    Task EnsureFoldersAsync(
        List<string> created,
        List<string> skipped,
        List<string> diagnostics,
        CancellationToken cancellationToken = default);

    Task<int> ResolveContentTypeFolderIdAsync(Guid folderKey, CancellationToken cancellationToken = default);

    Task<int> ResolveDataTypeFolderIdAsync(Guid folderKey, CancellationToken cancellationToken = default);
}

/// <summary>
/// Creates Document Type and Data Type folder trees. Element Types share Document Type containers in Umbraco 17/18.
/// </summary>
public sealed class StarterKitSchemaFolderInstaller : IStarterKitSchemaFolderInstaller
{
    private readonly IContentTypeContainerService _contentTypeFolders;
    private readonly IDataTypeContainerService _dataTypeFolders;
    private readonly ILogger<StarterKitSchemaFolderInstaller> _logger;
    private readonly ICoreScopeProvider _scopes;

    public StarterKitSchemaFolderInstaller(
        IContentTypeContainerService contentTypeFolders,
        IDataTypeContainerService dataTypeFolders,
        ILogger<StarterKitSchemaFolderInstaller> logger,
        ICoreScopeProvider scopes)
    {
        _contentTypeFolders = contentTypeFolders;
        _dataTypeFolders = dataTypeFolders;
        _logger = logger;
        _scopes = scopes;
    }

    public async Task EnsureFoldersAsync(
        List<string> created,
        List<string> skipped,
        List<string> diagnostics,
        CancellationToken cancellationToken = default)
    {
        await EnsureTreeAsync(
                "doc-folder:",
                SchemaFolderCatalog.DocumentTypeFolders,
                _contentTypeFolders,
                created,
                skipped,
                diagnostics,
                cancellationToken)
            .ConfigureAwait(false);

        await EnsureTreeAsync(
                "dt-folder:",
                SchemaFolderCatalog.DataTypeFolders,
                _dataTypeFolders,
                created,
                skipped,
                diagnostics,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<int> ResolveContentTypeFolderIdAsync(Guid folderKey, CancellationToken cancellationToken = default)
        => ResolveIdAsync(_contentTypeFolders, folderKey, cancellationToken);

    public Task<int> ResolveDataTypeFolderIdAsync(Guid folderKey, CancellationToken cancellationToken = default)
        => ResolveIdAsync(_dataTypeFolders, folderKey, cancellationToken);

    private async Task EnsureTreeAsync<TEntity>(
        string prefix,
        IReadOnlyList<(Guid Key, string Name, Guid? ParentKey)> folders,
        IEntityTypeContainerService<TEntity> service,
        List<string> created,
        List<string> skipped,
        List<string> diagnostics,
        CancellationToken cancellationToken)
        where TEntity : ITreeEntity
    {
        foreach ((Guid key, string name, Guid? parentKey) in folders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            EntityContainer? existing = await service.GetAsync(key).ConfigureAwait(false);
            if (existing is not null)
            {
                skipped.Add(prefix + name);
                continue;
            }

            Attempt<EntityContainer?, EntityContainerOperationStatus> attempt =
                await CreateLockedAsync(service, key, name, parentKey).ConfigureAwait(false);

            if (!attempt.Success || attempt.Result is null)
            {
                if (parentKey is null)
                {
                    EntityContainer? byName = (await service.GetAsync(name, 1).ConfigureAwait(false)).FirstOrDefault();
                    if (byName is not null)
                    {
                        skipped.Add(prefix + name + ":name-collision-preserved");
                        diagnostics.Add(prefix + name + ":status=" + attempt.Status);
                        continue;
                    }
                }

                throw new InvalidOperationException(
                    $"Failed to create folder '{prefix}{name}' ({key}): {attempt.Status}");
            }

            created.Add(prefix + name);
        }
    }

    /// <summary>
    /// Takes the write lock before Umbraco reads: Umbraco's folder save takes none, and on SQLite any other commit
    /// between its reads and its insert makes it retry for minutes (RELEASE-GATES §26).
    /// </summary>
    private async Task<Attempt<EntityContainer?, EntityContainerOperationStatus>> CreateLockedAsync<TEntity>(
        IEntityTypeContainerService<TEntity> service,
        Guid key,
        string name,
        Guid? parentKey)
        where TEntity : ITreeEntity
    {
        using ICoreScope scope = _scopes.CreateCoreScope();
        scope.WriteLock(Constants.Locks.ContentTypes);
        Attempt<EntityContainer?, EntityContainerOperationStatus> result =
            await service.CreateAsync(key, name, parentKey, Constants.Security.SuperUserKey).ConfigureAwait(false);
        scope.Complete();
        return result;
    }

    private async Task<int> ResolveIdAsync<TEntity>(
        IEntityTypeContainerService<TEntity> service,
        Guid folderKey,
        CancellationToken cancellationToken)
        where TEntity : ITreeEntity
    {
        cancellationToken.ThrowIfCancellationRequested();
        EntityContainer? container = await service.GetAsync(folderKey).ConfigureAwait(false);
        if (container is null)
        {
            _logger.LogWarning("Schema folder {FolderKey} was not found; using root parent.", folderKey);
            return Constants.System.Root;
        }

        return container.Id;
    }
}
