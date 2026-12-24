using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.Requests;

public sealed record RequestedPage(
    Guid Key,
    Guid SiteRootKey,
    string Name,
    bool VariesByCulture,
    DateTime ChangedUtc,
    IReadOnlyDictionary<string, string> CultureNames)
{
    public string NameIn(string? culture) =>
        culture is not null && CultureNames.TryGetValue(culture, out string? name) ? name : Name;
}

/// <summary>What was found. <paramref name="Pages"/> is empty when <paramref name="Total"/> is more than the limit.</summary>
public sealed record RequestedPages(int Total, IReadOnlyList<RequestedPage> Pages);

/// <summary>Finds pages in the content tree. Reads names and structure only, never page text.</summary>
public interface IContentRequestPages
{
    /// <summary>The page first, then the pages below it, parents before children. Nothing when the page does not exist or is in the bin.</summary>
    RequestedPages Find(Guid contentKey, bool includePagesBelow, int limit);

    IReadOnlyDictionary<Guid, RequestedPage> Get(IReadOnlyCollection<Guid> contentKeys);
}

/// <remarks>
/// The interface for a document in <see cref="IEntityService"/> differs between Umbraco 17 and 18, and one build serves
/// both. So that service only gives ids here, and <see cref="IContentService"/> gives the rest.
/// </remarks>
public sealed class UmbracoContentRequestPages : IContentRequestPages
{
    private readonly IEntityService _entities;
    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;

    public UmbracoContentRequestPages(IEntityService entities, IContentService content, IIdKeyMap idKeys)
    {
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
    }

    public RequestedPages Find(Guid contentKey, bool includePagesBelow, int limit)
    {
        if (Page(contentKey) is not { } page)
            return new RequestedPages(0, []);
        if (!includePagesBelow)
            return new RequestedPages(1, [page]);

        int id = _idKeys.GetIdForKey(contentKey, UmbracoObjectTypes.Document).Result;
        IEntitySlim[] below = [.. _entities.GetDescendants(id, UmbracoObjectTypes.Document).OrderBy(d => d.Level).ThenBy(d => d.ParentId).ThenBy(d => d.SortOrder)];
        return new RequestedPages(
            below.Length + 1,
            below.Length + 1 > limit ? [] : [page, .. below.Select(d => Page(d.Key)).OfType<RequestedPage>()]);
    }

    public IReadOnlyDictionary<Guid, RequestedPage> Get(IReadOnlyCollection<Guid> contentKeys) =>
        contentKeys.Distinct().Select(Page).OfType<RequestedPage>().ToDictionary(p => p.Key);

    private RequestedPage? Page(Guid key)
    {
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        if (!id.Success || _content.GetById(id.Result) is not { Trashed: false } content)
            return null;
        string[] path = content.Path.Split(',');
        Attempt<Guid> root = path.Length > 1 && int.TryParse(path[1], out int rootId)
            ? _idKeys.GetKeyForId(rootId, UmbracoObjectTypes.Document)
            : Attempt<Guid>.Fail();
        return root.Success
            ? new RequestedPage(
                content.Key,
                root.Result,
                content.Name ?? string.Empty,
                content.ContentType.Variations.HasFlag(ContentVariation.Culture),
                content.UpdateDate,
                content.AvailableCultures.ToDictionary(c => c, c => content.GetCultureName(c) ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            : null;
    }
}
