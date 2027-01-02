using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Search;

/// <summary>One result as shown: title, link and a short description.</summary>
public sealed record SearchResultItem(string Title, string Url, string? Description);

/// <summary>Search Results block (SK-08.9): the form, a status line, the results and pagination links.</summary>
public sealed record SearchResultsRenderModel(
    string? Heading,
    string Placeholder,
    string NoResultsText,
    string ActionUrl,
    string Query,
    IReadOnlyList<SearchResultItem> Results,
    long Total,
    int Page,
    int PageCount,
    int FirstNumber,
    string? PreviousUrl,
    string? NextUrl,
    string CssClasses,
    string? InlineStyle,
    string AnchorId,
    string InstanceId,
    HeadingValue? HeadingChrome = null);

/// <summary>
/// Maps <c>umbfySearchResults</c>. Reads <c>?q=</c> (the text) and <c>?p=</c> (the page) and searches the website
/// the page belongs to. Results depend on the query string, so the page is never output-cached.
/// </summary>
public sealed class SearchResultsBlockMapper : IUmbfyBlockMapper
{
    public const string QueryParameter = "q";
    public const string PageParameter = "p";
    public const int DefaultPageSize = 10;

    private readonly BlockMappingServices _services;
    private readonly ISiteSearch _search;
    private readonly IHttpContextAccessor _http;

    public SearchResultsBlockMapper(BlockMappingServices services, ISiteSearch search, IHttpContextAccessor http)
    {
        _services = services;
        _search = search;
        _http = http;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } = [SiteBuilderAliases.SearchResultsBlock];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        BlockAppearance look = _services.Appearance.Map(null, context.Settings);
        IPublishedContent? page = context.Render.CurrentPage;
        HttpContext? http = _http.HttpContext;
        if (look.Hidden || page is null || http is null)
        {
            return null;
        }

        Web.UmbfyOutputCachePolicy.DoNotStore(http);
        IPublishedElement c = context.Content;
        string actionUrl = page.Url();
        string? query = ExamineSiteSearch.Normalize(http.Request.Query[QueryParameter]);
        int pageNumber = int.TryParse(http.Request.Query[PageParameter], out int p) ? Math.Clamp(p, 1, 1000) : 1;
        int pageSize = Math.Clamp(PublishedValues.Int(c, "pageSize") ?? DefaultPageSize, 1, 50);

        SiteSearchResult result = query is null
            ? SiteSearchResult.Empty(string.Empty, pageSize)
            : _search.Search(Settings.UmbfySiteSettingsService.HomeOf(page), query, pageNumber, pageSize);

        IReadOnlyList<SearchResultItem> items = result.Hits
            .Select(h => new SearchResultItem(
                PublishedValues.Text(h.Page, SiteBuilderAliases.MetaTitle) ?? PublishedContentCompat.DisplayName(h.Page),
                h.Page.Url(),
                PublishedValues.Text(h.Page, SiteBuilderAliases.MetaDescription)))
            .Where(i => i.Title.Length > 0 && !string.IsNullOrWhiteSpace(i.Url) && i.Url != "#")
            .ToArray();

        HeadingValue heading = HeadingValue.Read(c, "heading");
        SearchResultsRenderModel model = new(
            heading.Text,
            PublishedValues.Text(c, "placeholder") ?? VisitorTexts.Current[FormTexts.SearchPlaceholder],
            PublishedValues.Text(c, "noResultsText") ?? VisitorTexts.Current[FormTexts.SearchNoResults],
            actionUrl,
            result.Query,
            items,
            result.Total,
            result.Page,
            result.PageCount,
            (result.Page - 1) * result.PageSize + 1,
            result.Page > 1 ? PageUrl(actionUrl, result.Query, result.Page - 1) : null,
            result.Page < result.PageCount ? PageUrl(actionUrl, result.Query, result.Page + 1) : null,
            BlockMappingServices.CssClasses("search-results", look),
            look.InlineStyle,
            look.AnchorId ?? "umbfy-search-results-" + context.InstanceId,
            context.InstanceId,
            heading);

        return new UmbfyBlockView(null, "SearchResults", "default", model, () => SearchResultsMarkup.Render(model));
    }

    internal static string PageUrl(string actionUrl, string query, int page) =>
        actionUrl + "?" + QueryParameter + "=" + Uri.EscapeDataString(query) + (page > 1 ? "&" + PageParameter + "=" + page : string.Empty);
}

/// <summary>Default markup for the Search Results block (used when no Razor view overrides it).</summary>
public static class SearchResultsMarkup
{
    public static string Render(SearchResultsRenderModel model)
    {
        string input = "umbfy-search-q-" + model.InstanceId;
        string status = "umbfy-search-status-" + model.InstanceId;
        StringBuilder sb = new();
        sb.Append("<section class=\"").Append(E(model.CssClasses)).Append("\" id=\"").Append(E(model.AnchorId)).Append('"');
        if (!string.IsNullOrEmpty(model.InlineStyle))
        {
            sb.Append(" style=\"").Append(E(model.InlineStyle)).Append('"');
        }

        sb.Append("><div class=\"umbfy-container umbfy-search-results\">");
        if (!string.IsNullOrWhiteSpace(model.Heading))
        {
            sb.Append(model.HeadingChrome is { } chrome
                ? Components.Rendering.HeadingMarkup.RenderBlockHeading(chrome, null, "umbfy-search-results__heading")
                : "<h2 class=\"umbfy-search-results__heading\">" + E(model.Heading) + "</h2>");
        }

        sb.Append("<form class=\"umbfy-search-results__form\" role=\"search\" method=\"get\" action=\"").Append(E(model.ActionUrl)).Append("\">")
            .Append("<label class=\"umbfy-visually-hidden\" for=\"").Append(input).Append("\">").Append(VisitorTexts.Html(FormTexts.Search)).Append("</label>")
            .Append("<input id=\"").Append(input).Append("\" class=\"umbfy-search-results__input\" type=\"search\" name=\"q\" maxlength=\"")
            .Append(ExamineSiteSearch.MaxQueryLength).Append("\" value=\"").Append(E(model.Query)).Append("\" placeholder=\"").Append(E(model.Placeholder))
            .Append("\" aria-describedby=\"").Append(status).Append("\">")
            .Append("<button class=\"" + StyleRegistry.ThemeDefaultButtonClasses + "\" type=\"submit\">").Append(VisitorTexts.Html(FormTexts.Search)).Append("</button></form>");

        sb.Append("<p class=\"umbfy-search-results__status\" id=\"").Append(status).Append("\" role=\"status\">");
        if (model.Query.Length > 0)
        {
            sb.Append(model.Total == 0
                ? E(model.NoResultsText)
                : VisitorTexts.Html(model.Total == 1 ? FormTexts.SearchResult : FormTexts.SearchResults, model.Total, model.Query) +
                  (model.PageCount > 1 ? " (" + VisitorTexts.Html(FormTexts.SearchPage, model.Page, model.PageCount) + ")" : string.Empty));
        }

        sb.Append("</p>");
        if (model.Results.Count > 0)
        {
            sb.Append("<ol class=\"umbfy-search-results__list\" start=\"").Append(model.FirstNumber).Append("\">");
            foreach (SearchResultItem item in model.Results)
            {
                sb.Append("<li class=\"umbfy-search-results__item\"><a class=\"umbfy-search-results__title\" href=\"").Append(E(item.Url)).Append("\">")
                    .Append(E(item.Title)).Append("</a>");
                if (!string.IsNullOrWhiteSpace(item.Description))
                {
                    sb.Append("<p class=\"umbfy-search-results__description\">").Append(E(item.Description)).Append("</p>");
                }

                sb.Append("</li>");
            }

            sb.Append("</ol>");
        }

        if (model.PreviousUrl is not null || model.NextUrl is not null)
        {
            sb.Append("<nav class=\"umbfy-search-results__pages\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.SearchPages)).Append("\">");
            if (model.PreviousUrl is not null)
            {
                sb.Append("<a rel=\"prev\" href=\"").Append(E(model.PreviousUrl)).Append("\">").Append(VisitorTexts.Html(FormTexts.Previous)).Append("</a>");
            }

            if (model.NextUrl is not null)
            {
                sb.Append("<a rel=\"next\" href=\"").Append(E(model.NextUrl)).Append("\">").Append(VisitorTexts.Html(FormTexts.Next)).Append("</a>");
            }

            sb.Append("</nav>");
        }

        return sb.Append("</div></section>").ToString();
    }

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
