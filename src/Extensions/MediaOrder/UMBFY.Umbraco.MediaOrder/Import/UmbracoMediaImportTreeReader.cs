using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.ContentTypeEditing;

namespace UMBFY.Umbraco.MediaOrder.Import;

/// <summary>Reads the media tree through Umbraco services (entity, media type and media type editing services).</summary>
public sealed class UmbracoMediaImportTreeReader : IMediaImportTreeReader
{
    private const int PageSize = 500;

    private readonly IEntityService _entityService;
    private readonly IMediaTypeService _mediaTypeService;
    private readonly IMediaTypeEditingService _mediaTypeEditingService;
    private HashSet<Guid>? _folderTypeKeys;
    private readonly Dictionary<string, ImportMediaType?> _fileTypeCache = new(StringComparer.OrdinalIgnoreCase);

    public UmbracoMediaImportTreeReader(
        IEntityService entityService,
        IMediaTypeService mediaTypeService,
        IMediaTypeEditingService mediaTypeEditingService)
    {
        _entityService = entityService;
        _mediaTypeService = mediaTypeService;
        _mediaTypeEditingService = mediaTypeEditingService;
    }

    public async Task<ImportNode?> GetNodeAsync(Guid key, CancellationToken cancellationToken)
    {
        if (_entityService.Get(key, UmbracoObjectTypes.Media) is not IContentEntitySlim entity || entity.Trashed)
            return null;

        HashSet<Guid> folderTypes = await GetFolderTypeKeysAsync().ConfigureAwait(false);
        return new ImportNode(entity.Key, entity.Name ?? string.Empty, entity.Path, entity.ContentTypeKey, folderTypes.Contains(entity.ContentTypeKey));
    }

    public async Task<IReadOnlyList<ImportNode>> GetChildrenAsync(Guid? parentKey, CancellationToken cancellationToken)
    {
        HashSet<Guid> folderTypes = await GetFolderTypeKeysAsync().ConfigureAwait(false);
        var children = new List<ImportNode>();
        int skip = 0;
        long total;
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            IEntitySlim[] page = _entityService
                .GetPagedChildren(parentKey, UmbracoObjectTypes.Media, skip, PageSize, out total)
                .ToArray();
            foreach (IEntitySlim child in page)
            {
                if (child.Trashed || child is not IContentEntitySlim content)
                    continue;

                children.Add(new ImportNode(
                    content.Key,
                    content.Name ?? string.Empty,
                    content.Path,
                    content.ContentTypeKey,
                    folderTypes.Contains(content.ContentTypeKey)));
            }

            skip += PageSize;
            if (page.Length == 0)
                break;
        }
        while (skip < total);

        return children;
    }

    public async Task<ImportMediaType?> GetFolderTypeAsync(Guid? parentTypeKey, CancellationToken cancellationToken)
    {
        PagedModel<IMediaType> folderTypes = await _mediaTypeEditingService.GetFolderMediaTypes(0, 100).ConfigureAwait(false);
        IMediaType? match = folderTypes.Items
            .OrderBy(t => t.Alias == "Folder" ? 0 : 1)
            .FirstOrDefault(t => IsAllowedUnder(parentTypeKey, t));
        return match is null ? null : new ImportMediaType(match.Key, match.Alias, match.Name ?? match.Alias);
    }

    public async Task<ImportMediaType?> GetFileTypeAsync(Guid? parentTypeKey, string extension, CancellationToken cancellationToken)
    {
        string cacheKey = $"{parentTypeKey}|{extension}";
        if (_fileTypeCache.TryGetValue(cacheKey, out ImportMediaType? cached))
            return cached;

        // Same choice as Umbraco's own upload: the first type accepting the extension that the parent allows.
        PagedModel<IMediaType> candidates = await _mediaTypeEditingService
            .GetMediaTypesForFileExtensionAsync(extension, 0, 100)
            .ConfigureAwait(false);
        IMediaType? match = candidates.Items.FirstOrDefault(t => IsAllowedUnder(parentTypeKey, t));
        ImportMediaType? result = match is null ? null : new ImportMediaType(match.Key, match.Alias, match.Name ?? match.Alias);
        _fileTypeCache[cacheKey] = result;
        return result;
    }

    private bool IsAllowedUnder(Guid? parentTypeKey, IMediaType candidate)
    {
        if (parentTypeKey is null)
            return candidate.AllowedAsRoot;

        IMediaType? parentType = _mediaTypeService.Get(parentTypeKey.Value);
        return parentType?.AllowedContentTypes?.Any(t => t.Key == candidate.Key) == true;
    }

    private async Task<HashSet<Guid>> GetFolderTypeKeysAsync()
    {
        if (_folderTypeKeys is not null)
            return _folderTypeKeys;

        PagedModel<IMediaType> folderTypes = await _mediaTypeEditingService.GetFolderMediaTypes(0, 100).ConfigureAwait(false);
        _folderTypeKeys = folderTypes.Items.Select(t => t.Key).ToHashSet();
        return _folderTypeKeys;
    }
}
