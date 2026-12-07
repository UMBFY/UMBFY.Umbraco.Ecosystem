using Examine;
using Examine.Search;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Infrastructure.Examine;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Search;

/// <summary>One search hit: a published page of the website.</summary>
public sealed record SiteSearchHit(IPublishedContent Page);

/// <summary>A page of search results.</summary>
public sealed record SiteSearchResult(string Query, IReadOnlyList<SiteSearchHit> Hits, long Total, int Page, int PageSize)
{
    public static SiteSearchResult Empty(string query, int pageSize) => new(query, [], 0, 1, pageSize);

    public int PageCount => PageSize <= 0 ? 0 : (int)Math.Ceiling(Total / (double)PageSize);
}

/// <summary>Searches the published pages of one website (SK-08.9).</summary>
public interface ISiteSearch
{
    SiteSearchResult Search(IPublishedContent root, string? query, int page, int pageSize);
}

/// <summary>
/// Site search on Umbraco's built-in External index (published content). Only the website's own pages are
/// searched (path below its Home) and pages with "Hide From Search Engines" are left out. The visitor's text is
/// passed as plain terms (<c>ManagedQuery</c>), never as Lucene syntax.
/// </summary>
public sealed class ExamineSiteSearch : ISiteSearch
{
    /// <summary>Longer queries are cut; the index does not need more and it bounds the work per request.</summary>
    public const int MaxQueryLength = 100;

    private readonly IExamineManager _examine;
    private readonly IPublishedContentQuery _content;
    private readonly ILogger<ExamineSiteSearch> _logger;

    public ExamineSiteSearch(IExamineManager examine, IPublishedContentQuery content, ILogger<ExamineSiteSearch> logger)
    {
        _examine = examine;
        _content = content;
        _logger = logger;
    }

    /// <summary>Trims and shortens the visitor's text; null when nothing is left to search for.</summary>
    public static string? Normalize(string? query)
    {
        string text = (query ?? string.Empty).Trim();
        if (text.Length > MaxQueryLength)
        {
            text = text[..MaxQueryLength];
        }

        return text.Length == 0 ? null : text;
    }

    public SiteSearchResult Search(IPublishedContent root, string? query, int page, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(root);
        pageSize = Math.Clamp(pageSize, 1, 50);
        page = Math.Max(1, page);
        string? text = Normalize(query);
        if (text is null || !_examine.TryGetIndex(Constants.UmbracoIndexes.ExternalIndexName, out IIndex? index))
        {
            return SiteSearchResult.Empty(text ?? string.Empty, pageSize);
        }

        try
        {
            string rootPath = PublishedContentCompat.Path(root);
            IBooleanOperation search = index.Searcher.CreateQuery(IndexTypes.Content)
                .ManagedQuery(text)
                .And().Field(UmbracoExamineFieldNames.IndexPathFieldName, (rootPath + ",").MultipleCharacterWildcard());
            IBooleanOperation visible = search.Not().Field(SiteBuilderAliases.NoIndex, "1");
            List<SiteSearchHit> hits = _content
                .Search(visible, (page - 1) * pageSize, pageSize, out long total)
                .Select(r => r.Content)
                .Where(c => c is not null)
                .Select(c => new SiteSearchHit(c!))
                .ToList();

            // Pages below Home only: the Home page is the website itself, not a result.
            return new SiteSearchResult(text, hits, total, page, pageSize);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Site search failed for {Root}", root.Key);
            return SiteSearchResult.Empty(text, pageSize);
        }
    }
}
