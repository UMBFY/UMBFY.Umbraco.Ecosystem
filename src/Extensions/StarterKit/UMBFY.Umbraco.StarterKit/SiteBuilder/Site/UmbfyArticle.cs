using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Site;

/// <summary>Render model for an <c>umbfyArticle</c> page.</summary>
public sealed record UmbfyArticle(
    string Title,
    DateTime? PublishedDate,
    string? DisplayDate,
    string? Author,
    string? Summary,
    UmbfyImage? Image,
    string BodyHtml,
    int ReadingMinutes,
    string? ParentTitle,
    string? ParentUrl)
{
    /// <summary>
    /// schema.org Article JSON-LD (safe to embed in a script element). Kept for copies of <c>Article.cshtml</c> made
    /// before 0.102; the packaged view no longer calls it because the page's graph in the head includes the Article.
    /// </summary>
    public string StructuredData(string? canonicalUrl, string siteName, string? absoluteImageUrl)
    {
        Dictionary<string, object?> data = new()
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Article",
            ["headline"] = Title,
            ["description"] = Summary,
            ["datePublished"] = PublishedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["author"] = Author is null ? null : new Dictionary<string, object?> { ["@type"] = "Person", ["name"] = Author },
            ["publisher"] = new Dictionary<string, object?> { ["@type"] = "Organization", ["name"] = siteName },
            ["image"] = absoluteImageUrl,
            ["mainEntityOfPage"] = canonicalUrl,
        };
        Dictionary<string, object?> compact = data.Where(kv => kv.Value is not null).ToDictionary(kv => kv.Key, kv => kv.Value);
        return JsonSerializer.Serialize(compact).Replace("</", "<\\/", StringComparison.Ordinal);
    }
}

public static partial class UmbfyArticleFactory
{
    private const int WordsPerMinute = 220;

    public static UmbfyArticle Create(IPublishedContent page, IUmbfyMediaResolver media, CultureInfo? culture = null)
    {
        ArgumentNullException.ThrowIfNull(page);
        culture ??= CultureInfo.CurrentCulture;
        DateTime? date = PublishedValues.Date(page, SiteBuilderAliases.ArticleDate);
        string body = RichText.Sanitize(PublishedValues.Html(page, SiteBuilderAliases.ArticleBody));

        IPublishedContent? parent = null;
        try
        {
            // AncestorsOrSelf has the same signature on Umbraco 17 and 18 (self first, then parents).
            parent = page.AncestorsOrSelf().Skip(1).FirstOrDefault();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            parent = null;
        }

        string? parentUrl = null;
        if (parent is not null)
        {
            try
            {
                string url = parent.Url();
                parentUrl = string.IsNullOrWhiteSpace(url) || url == "#" ? null : url;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                parentUrl = null;
            }
        }

        return new UmbfyArticle(
            PublishedContentCompat.DisplayName(page),
            date,
            date?.ToString("d MMMM yyyy", culture),
            PublishedValues.Text(page, SiteBuilderAliases.ArticleAuthor),
            PublishedValues.FirstText(page, SiteBuilderAliases.ArticleExcerpt, SiteBuilderAliases.MetaDescription),
            media.Image(page, SiteBuilderAliases.ArticleImage) ?? media.Image(page, SiteBuilderAliases.SocialImage),
            body,
            ReadingMinutes(body),
            parent is null ? null : UmbfySiteContextFactory.NavigationLabel(parent),
            parentUrl);
    }

    /// <summary>Estimated reading time (minimum one minute).</summary>
    public static int ReadingMinutes(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return 1;
        }

        string text = TagPattern().Replace(html, " ");
        int words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        return Math.Max(1, (int)Math.Ceiling(words / (double)WordsPerMinute));
    }

    [GeneratedRegex("<[^>]+>", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();
}
