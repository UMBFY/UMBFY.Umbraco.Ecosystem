using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Search;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>Every word the kit writes itself comes from Translation › Umbfy.Forms, in the page's language.</summary>
public sealed class VisitorTextsTests
{
    private static readonly string Package = Path.Combine(RepoRoot(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit");

    [Fact]
    public async Task Scope_AppliesToWhatRendersInsideIt_NestsAndEnds()
    {
        FormTexts danish = Texts((FormTexts.Search, "Søg"));
        FormTexts dutch = Texts((FormTexts.Search, "Zoeken"));

        using (VisitorTexts.Use(danish))
        {
            await Task.Yield();
            Assert.Equal("Søg", VisitorTexts.Current[FormTexts.Search]);
            using (VisitorTexts.Use(dutch))
            {
                Assert.Equal("Zoeken", VisitorTexts.Html(FormTexts.Search));
            }

            Assert.Equal("Søg", VisitorTexts.Current[FormTexts.Search]);
            Assert.Equal("Next", VisitorTexts.Current[FormTexts.Next]);
        }

        Assert.Equal("Search", VisitorTexts.Current[FormTexts.Search]);
    }

    [Fact]
    public async Task Scope_DoesNotLeakIntoAnotherRequest()
    {
        async Task<string> Render(string word)
        {
            using IDisposable scope = VisitorTexts.Use(Texts((FormTexts.Close, word)));
            await Task.Delay(5);
            return VisitorTexts.Html(FormTexts.Close);
        }

        string[] words = Enumerable.Range(0, 40).Select(i => "w" + i).ToArray();
        Assert.Equal(words, await Task.WhenAll(words.Select(Render)));
    }

    [Fact]
    public void Texts_AreEncoded_AndABrokenPlaceholderFallsBackToEnglish()
    {
        using IDisposable scope = VisitorTexts.Use(Texts(
            (FormTexts.Close, "<b>\"x\"</b>"),
            (FormTexts.BackTo, "Terug naar {0} {5}"),
            (FormTexts.Rating, "{0} af 5")));

        Assert.Equal("&lt;b&gt;&quot;x&quot;&lt;/b&gt;", VisitorTexts.Html(FormTexts.Close));
        Assert.Equal("Back to &lt;News&gt;", VisitorTexts.Html(FormTexts.BackTo, "<News>"));
        Assert.Equal("4 af 5", VisitorTexts.Html(FormTexts.Rating, 4));
    }

    [Fact]
    public void Search_AndHeader_UseThePageLanguage()
    {
        SearchResultsRenderModel results = new(null, "p", "none", "/s", "te", [new SearchResultItem("Te", "/te", null)], 12, 2, 3, 6, "/s?p=1", "/s?p=3", "c", null, "a", "i");
        HeaderSearchRenderModel header = new(new("f"), "/s", "p", "button", "id");
        Assert.Contains("12 results for “te” (page 2 of 3)", System.Net.WebUtility.HtmlDecode(SearchResultsMarkup.Render(results)));

        using IDisposable scope = VisitorTexts.Use(Pseudo());
        string html = SearchResultsMarkup.Render(results) + HeaderBuilderMarkup.RenderSearch(header);
        foreach (string english in new[] { ">Search<", ">Previous<", ">Next<", "results for", "Search results pages" })
        {
            Assert.DoesNotContain(english, html);
        }

        Assert.Contains("[Umbfy.Forms.SearchResults]", html);
    }

    [Fact]
    public void Renderers_HaveNoHardCodedVisitorWords()
    {
        // Only shown to editors in preview, or a product name.
        string[] allowed = ["Reel", "Video unavailable.", "No Instagram posts to show yet.", "Leave this empty"];
        Regex words = new("(?:aria-label|title|alt|placeholder)=\\\\\"([A-Z][a-z]+[^\"\\\\<]*)|(?<=[\"n]?>)([A-Z][a-z]+[^\"<>+(){};=]*)(?=<)");
        string[] files =
        [
            "Components/Marketing/MarketingMarkupRenderer.cs", "Components/Rendering/FoundationMarkupRenderer.cs",
            "Components/Rendering/TextSectionMarkupRenderer.cs", "SiteBuilder/Header/HeaderBuilderBlocks.cs",
            "SiteBuilder/Header/BottomDock.cs", "SiteBuilder/Search/SearchResultsBlock.cs", "SiteBuilder/Footers/FooterBuilderBlocks.cs",
        ];
        string[] found = files
            .SelectMany(f => File.ReadLines(Path.Combine(Package, f))
                .Where(l => l.Contains('"') && !l.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .SelectMany(l => words.Matches(l).Select(m => f + ": " + m.Value)))
            .Where(m => !allowed.Any(a => m.Contains(a, StringComparison.Ordinal)))
            .ToArray();
        Assert.Empty(found);
    }

    [Fact]
    public void Scripts_GetOnlyTranslatedTexts_AndCarryTheEnglishDefaults()
    {
        Assert.Equal(string.Empty, VisitorTexts.ScriptData(FormTexts.Default));
        Assert.Equal(string.Empty, VisitorTexts.ScriptData(Texts((FormTexts.Close, "Close"))));

        string data = VisitorTexts.ScriptData(Texts((FormTexts.Close, "</script><b>"), (FormTexts.Send, "Verstuur")));
        Assert.StartsWith("<script type=\"application/json\" id=\"umbfy-texts\">{\"close\":\"\\u003C/script", data);
        Assert.DoesNotContain("Verstuur", data);

        string all = VisitorTexts.ScriptData(Pseudo());
        string scripts = string.Concat(Directory.GetFiles(Path.Combine(Package, "Client/public"), "umbfy-*.js").Select(File.ReadAllText));
        MatchCollection used = Regex.Matches(scripts, "texts\\.(\\w+) \\?\\? \"([^\"]+)\"");
        Assert.Equal(17, used.Select(m => m.Groups[1].Value).Distinct().Count());
        foreach (Match m in used)
        {
            Match sent = Regex.Match(all, "\"" + m.Groups[1].Value + "\":\"\\[(Umbfy\\.Forms\\.\\w+)\\]\"");
            Assert.True(sent.Success, m.Value);
            Assert.Equal(FormTexts.Defaults[sent.Groups[1].Value], m.Groups[2].Value);
        }
    }

    private static FormTexts Texts(params (string Key, string Text)[] texts) => new(texts.ToDictionary(t => t.Key, t => t.Text));

    private static FormTexts Pseudo() => new(FormTexts.Defaults.Keys.ToDictionary(k => k, k => "[" + k + "]"));

    private static string RepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src/Extensions/StarterKit")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
