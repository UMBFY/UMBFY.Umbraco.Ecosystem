using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Inventory.Models;

namespace UMBFY.Umbraco.ContentStudio.Inventory;

public sealed class ContentInventoryService : IContentInventoryService
{
    private const int BatchSize = 100;

    private readonly IContentService _content;
    private readonly IContentTypeService _contentTypes;
    private readonly IIdKeyMap _idKeys;
    private readonly IContentStudioAccessService _access;
    private readonly ContentPublicationState _publication;
    private readonly IPublishedUrlProvider? _urls;
    private readonly ILogger<ContentInventoryService> _logger;

    public ContentInventoryService(
        IContentService content,
        IContentTypeService contentTypes,
        IIdKeyMap idKeys,
        IContentStudioAccessService access,
        ContentPublicationState publication,
        ILogger<ContentInventoryService> logger,
        IPublishedUrlProvider? urls = null)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _contentTypes = contentTypes ?? throw new ArgumentNullException(nameof(contentTypes));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _publication = publication ?? throw new ArgumentNullException(nameof(publication));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _urls = urls;
    }

    public async Task<ContentInventoryPage> GetPageAsync(
        IUser user,
        ContentInventoryQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        ContentAccessScope scope = _access.GetScope(user);
        if (scope.IsEmpty)
        {
            return EmptyPage(query);
        }

        if (query.SiteRootKey is Guid siteRoot
            && !await _access.CanBrowseAsync(user, siteRoot, cancellationToken).ConfigureAwait(false))
        {
            // Do not acknowledge existence of a restricted site root.
            return EmptyPage(query);
        }

        Dictionary<int, IContentType> typesById = _contentTypes.GetAll().ToDictionary(t => t.Id);
        var siteRootCache = new Dictionary<int, Guid?>();
        List<ContentInventoryItem> matches = [];
        int scanned = 0;
        bool truncated = false;

        foreach (IContent root in ResolveRoots(scope, query.SiteRootKey))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!scope.Contains(root.Path))
            {
                continue;
            }

            if (TryMatch(root, query, typesById, siteRootCache, includeParent: false, out ContentInventoryItem? rootItem)
                && rootItem is not null)
            {
                matches.Add(rootItem);
            }

            scanned++;
            if (scanned >= ContentInventoryQuery.MaxScan)
            {
                truncated = true;
                break;
            }

            int pageIndex = 0;
            long total;
            do
            {
                cancellationToken.ThrowIfCancellationRequested();
                IEnumerable<IContent> batch = _content.GetPagedDescendants(root.Id, pageIndex, BatchSize, out total);
                foreach (IContent node in batch)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    scanned++;
                    if (scanned > ContentInventoryQuery.MaxScan)
                    {
                        truncated = true;
                        break;
                    }

                    if (!scope.Contains(node.Path) || node.Trashed)
                    {
                        continue;
                    }

                    if (TryMatch(node, query, typesById, siteRootCache, includeParent: false, out ContentInventoryItem? item)
                        && item is not null)
                    {
                        matches.Add(item);
                    }
                }

                pageIndex++;
            }
            while (!truncated && pageIndex * BatchSize < total);

            if (truncated)
            {
                break;
            }
        }

        matches.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        int skip = query.NormalizedSkip;
        int take = query.NormalizedTake;
        ContentInventoryItem[] page = matches.Skip(skip).Take(take).ToArray();

        return new ContentInventoryPage
        {
            Items = page,
            Total = matches.Count,
            Skip = skip,
            Take = take,
            Truncated = truncated,
            Scanned = scanned,
        };
    }

    public async Task<ContentInventoryItem?> GetItemAsync(
        IUser user,
        Guid contentKey,
        string? culture,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        cancellationToken.ThrowIfCancellationRequested();
        if (contentKey == Guid.Empty
            || !await _access.CanBrowseAsync(user, contentKey, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        IContent? content = ByKey(contentKey);
        if (content is null || content.Trashed)
        {
            return null;
        }

        ContentAccessScope scope = _access.GetScope(user);
        if (!scope.Contains(content.Path))
        {
            return null;
        }

        IContentType? type = _contentTypes.Get(content.ContentTypeId);
        var query = new ContentInventoryQuery { Culture = culture };
        var siteRootCache = new Dictionary<int, Guid?>();
        return MapItem(content, type, query, siteRootCache, includeParent: true);
    }

    private IEnumerable<IContent> ResolveRoots(ContentAccessScope scope, Guid? siteRootKey)
    {
        if (siteRootKey is Guid key)
        {
            IContent? root = ByKey(key);
            if (root is not null && !root.Trashed && scope.Contains(root.Path))
            {
                yield return root;
            }

            yield break;
        }

        if (scope.Unrestricted)
        {
            foreach (IContent root in _content.GetRootContent().Where(c => !c.Trashed).OrderBy(c => c.SortOrder))
            {
                yield return root;
            }

            yield break;
        }

        foreach (string path in scope.StartNodePaths)
        {
            string idText = path.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault()
                            ?? string.Empty;
            if (!int.TryParse(idText, out int id))
            {
                continue;
            }

            IContent? node = _content.GetById(id);
            if (node is not null && !node.Trashed)
            {
                yield return node;
            }
        }
    }

    private bool TryMatch(
        IContent content,
        ContentInventoryQuery query,
        IReadOnlyDictionary<int, IContentType> typesById,
        IDictionary<int, Guid?> siteRootCache,
        bool includeParent,
        out ContentInventoryItem? item)
    {
        item = null;
        if (content.Trashed)
        {
            return false;
        }

        typesById.TryGetValue(content.ContentTypeId, out IContentType? type);
        string alias = type?.Alias ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(query.DocumentTypeAlias)
            && !string.Equals(alias, query.DocumentTypeAlias, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(query.Search)
            && (content.Name is null
                || content.Name.Contains(query.Search, StringComparison.OrdinalIgnoreCase) == false)
            && !alias.Contains(query.Search, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        IReadOnlySet<string> cultures = _publication.GetAvailableCultures(content);
        if (!string.IsNullOrWhiteSpace(query.Culture)
            && cultures.Count > 0
            && !cultures.Contains(query.Culture))
        {
            return false;
        }

        string status = ResolvePublicationStatus(content);
        if (!string.IsNullOrWhiteSpace(query.PublicationStatus)
            && !string.Equals(status, query.PublicationStatus, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        item = MapItem(content, type, query, siteRootCache, includeParent);
        return true;
    }

    private ContentInventoryItem MapItem(
        IContent content,
        IContentType? type,
        ContentInventoryQuery query,
        IDictionary<int, Guid?> siteRootCache,
        bool includeParent)
    {
        IReadOnlySet<string> cultures = _publication.GetAvailableCultures(content);
        Guid? siteRootKey = ResolveSiteRootKey(content.Path, siteRootCache);
        string? url = null;
        if (_publication.IsPublished(content) && _urls is not null)
        {
            try
            {
                url = _urls.GetUrl(
                    content.Key,
                    UrlMode.Relative,
                    string.IsNullOrWhiteSpace(query.Culture) ? null : query.Culture);
                if (string.Equals(url, "#", StringComparison.Ordinal))
                {
                    url = null;
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Content Studio could not resolve URL for {ContentKey}", content.Key);
            }
        }

        Guid? parentKey = null;
        if (includeParent && content.ParentId > 0)
        {
            parentKey = _content.GetById(content.ParentId)?.Key;
        }

        return new ContentInventoryItem
        {
            Key = content.Key,
            Name = content.Name ?? content.Key.ToString("D"),
            DocumentTypeAlias = type?.Alias ?? string.Empty,
            DocumentTypeName = type?.Name,
            ParentKey = parentKey,
            SiteRootKey = siteRootKey,
            Culture = string.IsNullOrWhiteSpace(query.Culture) ? null : query.Culture,
            AvailableCultures = cultures.OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToArray(),
            PublicationStatus = ResolvePublicationStatus(content),
            UpdateDate = new DateTimeOffset(DateTime.SpecifyKind(content.UpdateDate, DateTimeKind.Utc)),
            PublishedUrl = url,
            Path = content.Path,
        };
    }

    private string ResolvePublicationStatus(IContent content)
    {
        if (_publication.IsPublished(content))
        {
            return PublicationStatuses.Published;
        }

        return PublicationStatuses.Draft;
    }

    /// <summary>
    /// Loads a document by key. <c>IContentService.GetById(Guid)</c> moved to a base interface in
    /// Umbraco 18, so the key is mapped to the id (same API on 17 and 18).
    /// </summary>
    private IContent? ByKey(Guid key)
    {
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        return id.Success ? _content.GetById(id.Result) : null;
    }

    private Guid? ResolveSiteRootKey(string path, IDictionary<int, Guid?> cache)
    {
        string[] parts = path.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        // path is -1,{rootId},...
        if (parts.Length < 2 || !int.TryParse(parts[1], out int rootId))
        {
            return null;
        }

        if (cache.TryGetValue(rootId, out Guid? cached))
        {
            return cached;
        }

        Guid? key = _content.GetById(rootId)?.Key;
        cache[rootId] = key;
        return key;
    }

    private static ContentInventoryPage EmptyPage(ContentInventoryQuery query) => new()
    {
        Items = [],
        Total = 0,
        Skip = query.NormalizedSkip,
        Take = query.NormalizedTake,
        Truncated = false,
        Scanned = 0,
    };
}
