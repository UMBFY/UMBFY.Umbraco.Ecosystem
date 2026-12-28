using System.Globalization;
using Examine;
using Examine.Search;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Inventory;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Examine;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>
/// Finds candidates in the index of published pages and then checks each against the live page and the user's
/// permissions, because an index can be behind.
/// </summary>
public sealed class UmbracoPageLinkLibrary : IPageLinkLibrary
{
    public const int MaxSuggestions = 4;
    private const int MaxCandidates = 50;

    private readonly IExamineManager _examine;
    private readonly IContentService _content;
    private readonly IDataTypeService _dataTypes;
    private readonly IIdKeyMap _idKeys;
    private readonly IContentStudioAccessService _access;
    private readonly ContentPublicationState _publication;
    private readonly ILogger<UmbracoPageLinkLibrary> _logger;

    public UmbracoPageLinkLibrary(
        IExamineManager examine,
        IContentService content,
        IDataTypeService dataTypes,
        IIdKeyMap idKeys,
        IContentStudioAccessService access,
        ContentPublicationState publication,
        ILogger<UmbracoPageLinkLibrary> logger)
    {
        _examine = examine ?? throw new ArgumentNullException(nameof(examine));
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _dataTypes = dataTypes ?? throw new ArgumentNullException(nameof(dataTypes));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _publication = publication ?? throw new ArgumentNullException(nameof(publication));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<IReadOnlyList<PageLinkSuggestion>> SuggestAsync(
        IUser user,
        PageContentLink link,
        Guid siteRootKey,
        string? culture,
        IReadOnlyList<string> words,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(words);
        Attempt<int> root = _idKeys.GetIdForKey(siteRootKey, UmbracoObjectTypes.Document);
        int[] ids = root.Success ? Candidates(words, culture) : [];
        if (ids.Length == 0)
            return [];

        MultiNodePickerConfiguration? picker = await PickerAsync(link).ConfigureAwait(false);
        var ranked = _content.GetByIds(ids)
            .Where(c => IsUnder(c, root.Result) && _publication.IsPublished(c, culture) && Accepts(picker, c))
            .Select(c => (Page: c, Name: NameOf(c, culture)))
            .Select(c => (c.Page, c.Name, Score: PictureMatch.Score(words, PictureMatch.Words(c.Name))))
            .Where(c => c.Score > 0)
            .OrderByDescending(c => c.Score)
            .ThenBy(c => Array.IndexOf(ids, c.Page.Id));

        var suggestions = new List<PageLinkSuggestion>();
        foreach ((IContent page, string name, _) in ranked)
        {
            if (!await _access.CanBrowseAsync(user, page.Key, cancellationToken).ConfigureAwait(false))
                continue;
            suggestions.Add(new PageLinkSuggestion(page.Key, name));
            if (suggestions.Count == MaxSuggestions)
                break;
        }

        return suggestions;
    }

    public async Task<PageLinkValue?> ResolveAsync(
        IUser user,
        PageContentLink link,
        PageContentLinkChoice choice,
        string? culture,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(choice);
        string text = choice.Text?.Trim().ReplaceLineEndings(" ") ?? string.Empty;
        if (choice.DocumentKey is not { } key)
        {
            return link.Kind == PageLinkKinds.Link && PageLinks.SafeUrl(choice.Url) is { } url
                ? new PageLinkValue(null, url, text.Length > 0 ? text : url)
                : null;
        }

        return string.IsNullOrWhiteSpace(choice.Url)
            && Find(key) is { Trashed: false } page
            && Accepts(await PickerAsync(link).ConfigureAwait(false), page)
            && await _access.CanBrowseAsync(user, key, cancellationToken).ConfigureAwait(false)
                ? new PageLinkValue(key, null, text.Length > 0 ? text : NameOf(page, culture))
                : null;
    }

    private IContent? Find(Guid key)
    {
        // Looking up by key moved to another interface in Umbraco 18, so go through the id on both versions.
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        return id.Success ? _content.GetById(id.Result) : null;
    }

    private int[] Candidates(IReadOnlyList<string> words, string? culture)
    {
        if (words.Count == 0 || !_examine.TryGetIndex(Constants.UmbracoIndexes.ExternalIndexName, out IIndex? index))
            return [];
        try
        {
            string[] fields = string.IsNullOrWhiteSpace(culture)
                ? [UmbracoExamineFieldNames.NodeNameFieldName]
                : [UmbracoExamineFieldNames.NodeNameFieldName, $"{UmbracoExamineFieldNames.NodeNameFieldName}_{culture.ToLowerInvariant()}"];
            return
            [
                .. index.Searcher.CreateQuery(IndexTypes.Content)
                    .GroupedOr(fields, [.. words.Select(w => PictureMatch.Stem(w).MultipleCharacterWildcard())])
                    .Execute(new QueryOptions(0, MaxCandidates))
                    .Select(r => int.TryParse(r.Id, NumberStyles.None, CultureInfo.InvariantCulture, out int id) ? id : 0)
                    .Where(id => id > 0),
            ];
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Without suggestions the reviewer still has the page picker.
            _logger.LogWarning(ex, "Searching the site's pages for a link failed.");
            return [];
        }
    }

    /// <summary>Only the picker for several kinds of node has limits of its own.</summary>
    private async Task<MultiNodePickerConfiguration?> PickerAsync(PageContentLink link) =>
        link.EditorAlias == Constants.PropertyEditors.Aliases.MultiNodeTreePicker
            ? (await _dataTypes.GetAsync(link.DataTypeKey).ConfigureAwait(false))?.ConfigurationObject as MultiNodePickerConfiguration
            : null;

    private bool Accepts(MultiNodePickerConfiguration? picker, IContent page)
    {
        if (picker is null)
            return true;

        string[] types = picker.Filter?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        if (types.Length > 0 && !types.Any(t => Guid.TryParse(t, out Guid key)
                ? key == page.ContentType.Key
                : t.Equals(page.ContentType.Alias, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (picker.TreeSource?.StartNodeId is not { } start)
            return true;
        Attempt<int> id = _idKeys.GetIdForKey(start, UmbracoObjectTypes.Document);
        return id.Success && IsUnder(page, id.Result);
    }

    private static bool IsUnder(IContent page, int ancestorId) =>
        page.Path.Split(',').Contains(ancestorId.ToString(CultureInfo.InvariantCulture), StringComparer.Ordinal);

    private static string NameOf(IContent page, string? culture) =>
        (string.IsNullOrWhiteSpace(culture) ? null : page.GetCultureName(culture)) ?? page.Name ?? string.Empty;
}
