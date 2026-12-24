using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.Translation;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class TranslationTextTests
{
    [Theory]
    [InlineData("<p>Read <a href=\"/a?x=1&amp;y=2\">our <strong>prices</strong></a> now.</p>")]
    [InlineData("<h2>One</h2><ul><li>Two</li><li>Three<br>four</li></ul>")]
    [InlineData("<p>a &lt; b &amp; c&nbsp;d</p><hr><p><img src=\"x.jpg\" alt=\"a > b\"/></p>")]
    [InlineData("<p>not <b>closed</p>")]
    [InlineData("<!-- <p>note</p> --><script>if (a < b) { alert('<p>'); }</script><p>Text</p>")]
    [InlineData("plain")]
    public void Html_ComesBackUnchanged_WhenTheTextIsUnchanged(string markup)
    {
        TextTemplate template = TextTemplate.Html(markup);
        Assert.Equal(markup, string.Concat(template.Parts.Select((p, i) => template.Restore(i, p.Text, out _) ?? template.Original(i))));
        Assert.DoesNotContain(template.Parts, p => p.Text.Contains("href", StringComparison.Ordinal) || p.Text.Contains("script", StringComparison.Ordinal));
    }

    [Fact]
    public void Links_MayMoveInASentence_ButKeepTheirAddress()
    {
        TextTemplate template = TextTemplate.Html("<p>See <a href=\"/a\">prices</a> and <em>times</em>.</p>");
        Assert.Equal("<1>See <2>prices</2> and <3>times</3>.</1>", template.Parts.Single().Text);
        Assert.Equal(
            "<p><em>Tider</em> og <a href=\"/a\">priser</a> &lt; her.</p>",
            template.Restore(0, "<1><3>Tider</3> og <2>priser</2> &lt; her.</1>", out _));
    }

    [Theory]
    [InlineData("<1>See prices</1>")]
    [InlineData("<1>See <2>prices</1></2>")]
    [InlineData("<1>See <2>prices</2> <2>again</2></1>")]
    [InlineData("<1>See <2>prices</2><9/></1>")]
    [InlineData("<1>See <2>prices</2><script>x</script></1>")]
    [InlineData("<1>See <a href=\"//evil.example\"><2>prices</2></a></1>")]
    [InlineData("<2><1>See prices</1></2>")]
    [InlineData(" ")]
    public void ChangedStructure_IsRefused(string answer)
    {
        TextTemplate template = TextTemplate.Html("<p>See <a href=\"/a\">prices</a></p>");
        Assert.Null(template.Restore(0, answer, out string? problem));
        Assert.NotNull(problem);
    }

    [Fact]
    public void ListItems_KeepTheirOrder()
    {
        TextTemplate template = TextTemplate.Html("<ul><li>One</li><li>Two</li></ul>");
        Assert.Null(template.Restore(0, "<1><3>To</3><2>En</2></1>", out _));
        Assert.Equal("<ul><li>En</li><li>To</li></ul>", template.Restore(0, "<1><2>En</2><3>To</3></1>", out _));
    }

    [Fact]
    public void LongText_IsSplitIntoSmallCalls_InPageOrder()
    {
        TranslationText text = Text(string.Join("\n\n", Enumerable.Range(0, 60).Select(i => $"Paragraph {i} " + new string('x', 400))));
        IReadOnlyList<TranslationPart> parts = TranslationPrompt.Parts([text]);
        IReadOnlyList<IReadOnlyList<TranslationPart>> calls = TranslationPrompt.Calls(parts);

        Assert.Equal(60, parts.Count);
        Assert.True(calls.Count > 3);
        Assert.Equal(parts, calls.SelectMany(c => c));
        Assert.All(calls, c => Assert.InRange(c.Sum(p => p.Source.Length), 1, 6_000));
    }

    [Theory]
    [InlineData("Hi {{name}}, call us", "Hej, ring til os", "must keep {{name}}")]
    [InlineData("Mail info@example.com for help", "Skriv til os for hjælp", "must keep info@example.com")]
    [InlineData("We repair every bicycle in one day", "We repair every bicycle in one day", "was not translated")]
    [InlineData("Short", "Alt for lang en tekst til feltet", "the field allows 20")]
    [InlineData("Short", "", "is empty")]
    public void UnusableAnswer_IsRefusedWithAReason(string source, string answer, string problem)
    {
        IReadOnlyList<TranslationPart> parts = TranslationPrompt.Parts([Text(source, maxChars: source == "Short" ? 20 : null), Text("Good")]);
        (IReadOnlyDictionary<string, string> accepted, string? reason) = TranslationPrompt.Read(
            parts, JsonSerializer.Serialize(new { t1 = answer, t2 = "God" }), sameLanguage: false);

        Assert.Equal("God", Assert.Single(accepted).Value);
        Assert.Contains(problem, reason, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("nothing")]
    [InlineData("{\"t1\":\"a\",\"t1\":\"b\"}")]
    [InlineData("{\"t1\":5}")]
    [InlineData(null)]
    public void MalformedAnswer_GivesNothing(string? json)
    {
        (IReadOnlyDictionary<string, string> accepted, string? problem) = TranslationPrompt.Read(TranslationPrompt.Parts([Text("One")]), json, false);
        Assert.Empty(accepted);
        Assert.NotNull(problem);
    }

    [Fact]
    public void Prompt_SendsMarksAndNames_ButNoMarkup()
    {
        TranslationText body = Text("<p>Acme <a href=\"/secret-path\">prices</a></p>") with { Kind = PropertyEditorKind.RichText };
        string sent = string.Join('\n', TranslationPrompt.Segments("Home", TranslationPrompt.Parts([body]), ["Acme", "Unused Ltd"], []).Select(s => s.Text));
        Assert.Contains("<1>Acme <2>prices</2></1>", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-path", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("Unused Ltd", sent, StringComparison.Ordinal);
        Assert.Contains("Danish", TranslationPrompt.Instructions("en-US", "da-DK"), StringComparison.Ordinal);
    }

    [Fact]
    public void Findings_ShowChangedNumbers_LostNames_AndLongSearchTexts()
    {
        TranslationText text = Text("Acme repairs 250 bikes") with { Translation = "Vi reparerer 350 cykler " + new string('x', 60), Role = SemanticRole.SeoTitle };
        IReadOnlyList<PageQualityFinding> findings = TranslationPrompt.Check(text, ["Acme"]);
        Assert.Equal(["250", "350"], findings.Where(f => f.Rule == PageQualityRules.NumberChanged).Select(f => f.Detail).Order());
        Assert.Contains(findings, f => f is { Rule: PageQualityRules.NameChanged, Detail: "Acme" });
        Assert.Contains(findings, f => f.Rule == PageQualityRules.SeoTitleLength);
        Assert.Empty(TranslationPrompt.Check(Text("Acme repairs 250 bikes") with { Translation = "Acme reparerer 250 cykler" }, ["Acme"]));
    }

    private static TranslationText Text(string source, int? maxChars = null) => new()
    {
        Id = source, GroupId = "g", GroupName = "Block", Name = "Text", Kind = PropertyEditorKind.LongText, Source = source, MaxChars = maxChars,
    };
}
