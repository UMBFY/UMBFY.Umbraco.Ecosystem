using System.Reflection;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.105: the article's text column follows the theme (narrow width + 8rem, 44–52rem) instead of the bare narrow
/// container, and the page's own Page Layout widens or narrows it.
/// </summary>
public sealed class ArticleWidthTests
{
    private static string Css() => File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    [Fact]
    public void The_default_article_column_follows_the_theme_within_a_readable_range()
    {
        string css = Css();
        Assert.Contains("clamp(44rem, calc(var(--umbfy-container-narrow, 40rem) + 8rem), 52rem)", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-article .umbfy-container--narrow { max-width: var(--umbfy-article-text); }", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-article .umbfy-article__image.umbfy-container { max-width: var(--umbfy-article-media); }", css, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(".umbfy-layout--narrow .umbfy-article {")]
    [InlineData(".umbfy-layout--wide .umbfy-article {")]
    [InlineData(":is(.umbfy-layout--full, .umbfy-layout--landing) .umbfy-article {")]
    public void Every_page_layout_sets_its_own_article_width(string selector) =>
        Assert.Contains(selector, Css(), StringComparison.Ordinal);

    [Fact]
    public void The_article_view_still_marks_the_columns_it_sizes()
    {
        string view = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Views/Umbfy/Article.cshtml"));
        Assert.Contains("umbfy-article__body umbfy-container umbfy-container--narrow", view, StringComparison.Ordinal);
        Assert.Contains("umbfy-article__image umbfy-container", view, StringComparison.Ordinal);
    }

    private static string Root()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (!System.IO.File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir;
    }
}
