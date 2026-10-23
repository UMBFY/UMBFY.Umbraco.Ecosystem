using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.94: Text Section styles and the shared long-form typography.</summary>
public sealed class Sk094TextSectionTests
{
    private static readonly string Root = FindRoot();
    private static readonly string Css = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css");

    [Theory]
    [InlineData("Standard", "default")]
    [InlineData("Centred", "centered")]
    [InlineData("Reading Width", "narrow")]
    [InlineData("Heading Beside", "split")]
    [InlineData("Two Columns", "columns")]
    [InlineData("Highlight Box", "highlight")]
    [InlineData("nonsense", "default")]
    [InlineData(null, "default")]
    public void Normalizes_IdsAndNames(string? value, string expected) => Assert.Equal(expected, TextSectionLayout.Normalize(value));

    [Fact]
    public void Classes_KeepCentredTextCentred_AndMarkEveryStyle()
    {
        Assert.Equal("umbfy-text-section--centered umbfy-text-center", TextSectionLayout.Classes("centered"));
        Assert.Equal("umbfy-text-section--highlight", TextSectionLayout.Classes("highlight"));
        Assert.True(TextSectionLayout.HeadingBeside("split"));
        Assert.False(TextSectionLayout.HeadingBeside("default"));
    }

    [Fact]
    public void Registry_ListsEveryStyle()
    {
        Assert.Equal(TextSectionLayout.Variants, TextSectionComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal("Centred", TextSectionComponent.Instance.SupportedVariants.Single(v => v.Id == "centered").Name);
    }

    [Fact]
    public void Css_HasEveryStyle_AndOneSetOfLongFormRules()
    {
        foreach (string rule in new[]
                 {
                     ".umbfy-text-section--narrow", ".umbfy-text-section__split", ".umbfy-text-section__head { position: sticky;",
                     ".umbfy-text-section--columns .umbfy-text-section__body { columns: 2;", ".umbfy-text-section__box {",
                     ":is(.umbfy-prose, .umbfy-text-section__body, .umbfy-richtext) blockquote",
                     ":is(.umbfy-prose, .umbfy-text-section__body, .umbfy-richtext) table { display: block; max-width: 100%; overflow-x: auto;",
                     ":is(.umbfy-prose, .umbfy-text-section__body, .umbfy-richtext) hr",
                     ":is(.umbfy-prose, .umbfy-text-section__body, .umbfy-richtext) :not(pre) > code",
                 })
        {
            Assert.Contains(rule, Css, StringComparison.Ordinal);
        }

        Assert.DoesNotContain(".umbfy-prose blockquote {", Css, StringComparison.Ordinal); // folded into the shared rules
    }

    [Fact]
    public void Picker_DrawsEveryStyle()
    {
        string variants = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/shared/variants.ts");
        string picker = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/property-editors/variant-picker.element.ts");
        foreach (string layout in new[] { "text-standard", "text-centred", "text-narrow", "text-beside", "text-columns", "text-highlight" })
        {
            Assert.Contains('"' + layout + '"', variants, StringComparison.Ordinal);
            Assert.True(picker.Contains("data-layout=\"" + layout + "\"", StringComparison.Ordinal) || picker.Contains("data-layout^=\"text-\"", StringComparison.Ordinal), layout);
        }
    }

    private static string Read(string relative) => File.ReadAllText(Path.Combine(Root, relative));

    private static string FindRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
