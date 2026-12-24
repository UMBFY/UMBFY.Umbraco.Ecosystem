using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.PageContent;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>Every check has a page that fails it; <see cref="GoodPage_HasNoFindings"/> is the page that passes them all.</summary>
public sealed class PageQualityCheckerTests
{
    private const string Intro = "Our workshop in the old harbour repairs every kind of city bicycle.";
    private static readonly string SeoTitle = new('t', 45);
    private static readonly string SeoDescription = new('d', 120);

    [Fact]
    public void GoodPage_HasNoFindings() => Assert.Empty(PageQualityChecker.Check(
        [Page(), Block("s1", Rich($"<h2>Repairs</h2><p>{Intro}</p><h3>Prices</h3><p>See <a href=\"/prices\">prices</a>.</p>"))]));

    [Fact]
    public void PageFields_AreCheckedOnlyWhenTheyAreMapped()
    {
        Assert.Equal(PageQualityRules.PageFieldsNotMapped, Assert.Single(Rules(Block("s1", Good()))));
        Assert.Equal(
            [PageQualityRules.PageHeadingMissing, PageQualityRules.SeoTitleMissing, PageQualityRules.SeoDescriptionMissing],
            Rules(Block(PageContentSection.PageFieldsId, Text("Open every weekday", SemanticRole.SupportingHeading)), Block("s1", Good())));
    }

    [Theory]
    [InlineData(29, true)]
    [InlineData(30, false)]
    [InlineData(60, false)]
    [InlineData(61, true)]
    public void SeoTitle_Length(int length, bool reported) =>
        Assert.Equal(reported, Rules(Page(title: new string('t', length)), Block("s1", Good())).Contains(PageQualityRules.SeoTitleLength));

    [Theory]
    [InlineData(69, true)]
    [InlineData(160, false)]
    [InlineData(161, true)]
    public void SeoDescription_Length(int length, bool reported) =>
        Assert.Equal(reported, Rules(Page(description: new string('d', length)), Block("s1", Good())).Contains(PageQualityRules.SeoDescriptionLength));

    [Fact]
    public void ShortTitleInJapanese_IsNotTooShort() =>
        Assert.DoesNotContain(PageQualityRules.SeoTitleLength, Rules(Page(title: "港の自転車修理工房"), Block("s1", Good())));

    [Fact]
    public void Intro_MustBeInTheFirstTwoBlocks()
    {
        PageContentSection[] late = [Page(), Block("a", Text("Welcome")), Block("b", Text("Hello")), Block("c", Good())];
        Assert.Equal(PageQualityRules.IntroMissing, Assert.Single(Rules(late)));
        Assert.DoesNotContain(PageQualityRules.IntroMissing, Rules(Page(), Block("a", Text("当店は港の近くであらゆる種類の自転車を修理しています。"))));
    }

    [Theory]
    [InlineData("<h2>A</h2><h4>B</h4>", true)]
    [InlineData("<h4>A</h4>", true)]
    [InlineData("<h3>A</h3><h4>B</h4><h2>C</h2>", false)]
    public void Headings_MustNotSkipALevel(string html, bool reported) =>
        Assert.Equal(reported, Rules(Page(), Block("s1", Good(), Rich(html))).Contains(PageQualityRules.HeadingOrder));

    [Fact]
    public void LongParagraph_IsReported_ButTheSameTextInParagraphsIsNot()
    {
        string[] words = [.. Enumerable.Range(0, 130).Select(i => "word" + (char)('a' + (i % 26)) + (char)('a' + (i / 26)))];
        Assert.Contains(PageQualityRules.LongParagraph, Rules(Page(), Block("s1", Rich($"<p>{string.Join(' ', words)}</p>"))));
        Assert.DoesNotContain(PageQualityRules.LongParagraph, Rules(Page(), Block("s1", Rich(
            $"<p>{string.Join(' ', words.Take(65))}</p><p>{string.Join(' ', words.Skip(65))}</p>"))));
    }

    [Fact]
    public void Repetition_IsReportedAcrossBlocks_AndNotForSearchTexts()
    {
        PageQualityFinding repeated = Assert.Single(
            PageQualityChecker.Check([Page(), Block("a", Good()), Block("b", Text(Intro.ToUpperInvariant()))]));
        Assert.Equal((PageQualityRules.RepeatedText, "b"), (repeated.Rule, repeated.SectionId));

        PageContentSection[] stuffed =
        [
            Page(),
            Block("a", Good(), Text("Cheap bicycle repair Copenhagen now. Try cheap bicycle repair Copenhagen. We do cheap bicycle repair Copenhagen. "
                + "Best cheap bicycle repair Copenhagen.")),
        ];
        Assert.Contains(PageQualityChecker.Check(stuffed), f => f is { Rule: PageQualityRules.RepeatedPhrase, Detail: "cheap bicycle repair copenhagen" });
        Assert.DoesNotContain(PageQualityRules.RepeatedText, Rules(Page(description: Intro + " " + Intro), Block("a", Good())));
    }

    [Theory]
    [InlineData("Call [insert phone] today", true)]
    [InlineData("Lorem ipsum dolor", true)]
    [InlineData("Hello {{name}}", true)]
    [InlineData("Our to-do list [see below]", false)]
    public void Placeholders_AreReported(string text, bool reported) =>
        Assert.Equal(reported, Rules(Page(), Block("s1", Good(), Text(text))).Contains(PageQualityRules.PlaceholderText));

    [Fact]
    public void MissingLink_IsNotReported_WhenAnEditorStillHasALinkToFill()
    {
        PageContentSection block = Block("s1", Text(Intro));
        Assert.Contains(PageQualityRules.NoLink, Rules(Page(), block));
        Assert.DoesNotContain(PageQualityRules.NoLink, Rules(Page(), block with { Gaps = [new(PageContentGapKinds.Link, "cta", "CTA", false)] }));
    }

    [Theory]
    [InlineData("Trusted by 1,200 customers", "over 1.200 customers", "")]
    [InlineData("Trusted by 1,300 customers", "over 1.200 customers", "1,300")]
    [InlineData("Follow these 3 steps", "", "")]
    [InlineData("Save 5% today", "", "5%")]
    [InlineData("From € 9", "", "€ 9")]
    [InlineData("Rated 4.5", "rated 4,5 by users", "")]
    [InlineData("Rated 4.5", "45 users", "4.5")]
    [InlineData("Uses HTML50 and B2B", "", "")]
    public void Numbers_MustComeFromTheSuppliedInformation(string text, string source, string unverified) =>
        Assert.Equal(unverified, string.Join('|', PageQualityChecker.UnverifiedFacts([Text(text)], [source])));

    [Fact]
    public void Links_MustComeFromTheSuppliedInformation()
    {
        PageContentValue value = Rich("<p><a href=\"https://a.example/x/\">a</a> <a href=\"/made-up\">b</a> <a href=\"mailto:me@a.example\">c</a> <a href=\"#top\">d</a></p>");
        PageContentValue list = Text(string.Empty) with { Kind = PropertyEditorKind.BlockList, Items = [new PageContentItem([value])] };
        Assert.Equal(["/made-up"], PageQualityChecker.UnverifiedFacts([list], ["See https://a.example/x and me@a.example"]));
        Assert.Contains(PageQualityRules.UnverifiedFact, Rules(Page(), Block("s1", Good()) with { UnverifiedFacts = ["/made-up"] }));
    }

    [Fact]
    public void FailedSections_AreNotChecked() =>
        Assert.Empty(PageQualityChecker.Check([Page(), Block("s1", Good()), Block("s2", Text("lorem ipsum")) with { State = PageSectionStates.Failed }]));

    private static IReadOnlyList<string> Rules(params PageContentSection[] sections) => [.. PageQualityChecker.Check(sections).Select(f => f.Rule)];

    private static PageContentSection Page(string? title = null, string? description = null) => Block(
        PageContentSection.PageFieldsId,
        Text("City bicycle repairs", SemanticRole.PageHeading),
        Text(title ?? SeoTitle, SemanticRole.SeoTitle),
        Text(description ?? SeoDescription, SemanticRole.SeoDescription));

    private static PageContentSection Block(string id, params PageContentValue[] values) =>
        new() { SectionId = id, Name = id, State = PageSectionStates.Written, Values = values };

    private static PageContentValue Good() => Rich($"<p>{Intro} <a href=\"/more\">More</a></p>");

    private static PageContentValue Rich(string html) => new() { Key = "body", Name = "Body", Kind = PropertyEditorKind.RichText, Text = html };

    private static PageContentValue Text(string text, string key = "text") => new() { Key = key, Name = key, Kind = PropertyEditorKind.ShortText, Text = text };
}
