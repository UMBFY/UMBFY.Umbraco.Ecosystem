using System.Reflection;
using Xunit;
using Microsoft.AspNetCore.Http;
using UMBFY.Umbraco.StarterKit.Components;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.104 (#438): a registered layout may bring a stylesheet of its own. It has to be a plain path under
/// /App_Plugins/, it is linked once per page however many blocks use the layout, in a fixed order, and only on a
/// page that actually rendered it.
/// </summary>
public sealed class CustomLayoutStylesheetTests
{
    private static CustomComponentVariant Layout(string id, string? sheet) => new(
        ComponentId: "umbfy.component.hero",
        Id: id,
        Name: "Split hero",
        Description: "Headline beside a photograph.",
        Stylesheet: sheet);

    [Theory]
    [InlineData("/App_Plugins/Acme/acme-hero.css")]
    [InlineData("/App_Plugins/Acme/css/hero.min.css")]
    [InlineData("/App_Plugins/Acme/hero.css?v=3")]
    public void AStylesheetUnderAppPlugins_IsAccepted(string path) =>
        Assert.Null(CustomComponentVariantRules.Reject(Layout("acme.split-hero", path)));

    [Theory]
    [InlineData("https://cdn.example.com/hero.css")]          // offsite: would leak the page to a third party
    [InlineData("//cdn.example.com/hero.css")]                // network-path reference, same thing
    [InlineData("/App_Plugins/../wwwroot/secrets.css")]       // traversal out of the folder
    [InlineData("/App_Plugins/Acme/..%2fhero.css")]
    [InlineData("/css/site.css")]                             // outside the one folder a vendor owns
    [InlineData("/App_Plugins/Acme/hero.js")]                 // not a stylesheet
    [InlineData("/App_Plugins/Acme\\hero.css")]
    public void AStylesheetThatIsNotAPlainPathUnderAppPlugins_IsRefused(string path)
    {
        string? refusal = CustomComponentVariantRules.Reject(Layout("acme.split-hero", path));
        Assert.NotNull(refusal);
        Assert.Contains("acme.split-hero", refusal, StringComparison.Ordinal);
    }

    [Fact]
    public void ALayoutWithNoStylesheet_IsStillFine() =>
        Assert.Null(CustomComponentVariantRules.Reject(Layout("acme.split-hero", null)));

    [Fact]
    public void WithNothingRegistered_APageNeedNotLook()
    {
        CustomLayoutStylesheets sheets = new();
        Assert.True(sheets.IsEmpty);
        Assert.Empty(sheets.Hrefs(["acme.split-hero"]));
    }

    [Fact]
    public void OnlyTheLayoutsThePageRendered_AreLinked()
    {
        CustomLayoutStylesheets sheets = new();
        sheets.Publish(
        [
            Layout("acme.split-hero", "/App_Plugins/Acme/hero.css"),
            Layout("beta.wide-cards", "/App_Plugins/Beta/cards.css"),
        ]);

        Assert.False(sheets.IsEmpty);
        Assert.Equal(["/App_Plugins/Beta/cards.css"], sheets.Hrefs(["beta.wide-cards"]));
        Assert.Empty(sheets.Hrefs([]));
        Assert.Empty(sheets.Hrefs(["umbfy.component.hero", "centered"]));
    }

    [Fact]
    public void OneFile_IsLinkedOnce_HoweverManyLayoutsOrBlocksAskForIt()
    {
        CustomLayoutStylesheets sheets = new();
        sheets.Publish(
        [
            Layout("acme.split-hero", "/App_Plugins/Acme/acme.css"),
            Layout("acme.wide-cards", "/App_Plugins/Acme/acme.css"),
        ]);

        Assert.Equal(
            ["/App_Plugins/Acme/acme.css"],
            sheets.Hrefs(["acme.wide-cards", "acme.split-hero", "acme.split-hero"]));
    }

    [Fact]
    public void TheOrder_FollowsTheLayoutId_SoItIsTheSameOnEveryRequest()
    {
        CustomLayoutStylesheets sheets = new();
        sheets.Publish(
        [
            Layout("zeta.one", "/App_Plugins/Zeta/one.css"),
            Layout("acme.two", "/App_Plugins/Acme/two.css"),
            Layout("beta.three", "/App_Plugins/Beta/three.css"),
        ]);

        string[] expected = ["/App_Plugins/Acme/two.css", "/App_Plugins/Beta/three.css", "/App_Plugins/Zeta/one.css"];
        Assert.Equal(expected, sheets.Hrefs(["zeta.one", "beta.three", "acme.two"]));
        Assert.Equal(expected, sheets.Hrefs(["acme.two", "zeta.one", "beta.three"]));
    }

    [Fact]
    public void ALayoutWhoseStylesheetTheRulesRefuse_ContributesNothing()
    {
        CustomLayoutStylesheets sheets = new();
        sheets.Publish([Layout("acme.split-hero", "https://cdn.example.com/hero.css")]);

        Assert.True(sheets.IsEmpty);
        Assert.Empty(sheets.Hrefs(["acme.split-hero"]));
    }

    [Fact]
    public void TheRenderer_NotesOnlyNamespacedLayouts()
    {
        DefaultHttpContext context = new();
        RenderedCustomLayouts.Record(context, "centered");          // a packaged layout brings no stylesheet
        RenderedCustomLayouts.Record(context, null);
        RenderedCustomLayouts.Record(context, string.Empty);
        Assert.Empty(RenderedCustomLayouts.Used(context));

        RenderedCustomLayouts.Record(context, "acme.split-hero");
        RenderedCustomLayouts.Record(context, "acme.split-hero");   // two blocks, one entry
        RenderedCustomLayouts.Record(context, "beta.wide-cards");
        Assert.Equal(["acme.split-hero", "beta.wide-cards"], RenderedCustomLayouts.Used(context).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void WithNoRequest_NothingIsNotedAndNothingBreaks()
    {
        RenderedCustomLayouts.Record(null, "acme.split-hero");
        Assert.Empty(RenderedCustomLayouts.Used(null));
    }

    [Fact]
    public void TheHead_LinksTheStylesheetsOfTheLayoutsThisPageRendered()
    {
        CustomLayoutStylesheets sheets = new();
        sheets.Publish(
        [
            Layout("acme.split-hero", "/App_Plugins/Acme/hero.css"),
            Layout("beta.wide-cards", "/App_Plugins/Beta/cards.css"),
        ]);

        DefaultHttpContext context = new();
        RenderedCustomLayouts.Record(context, "acme.split-hero");

        Assert.Equal(
            ["/App_Plugins/Acme/hero.css"],
            sheets.Hrefs(RenderedCustomLayouts.Used(context)));
    }

    [Fact]
    public void TheHeadHelper_EmitsTheLinksLastOfTheStylesheets()
    {
        string source = File.ReadAllText(Path.Combine(ProjectRoot(), "SiteBuilder", "UmbfyHtmlHelperExtensions.cs"));
        int theme = source.IndexOf("site.ThemeStylesheet.Href is { } href", StringComparison.Ordinal);
        int components = source.IndexOf("Append(ComponentsStylesheet)", StringComparison.Ordinal);
        int custom = source.IndexOf("layoutSheets.Hrefs(RenderedCustomLayouts.Used(", StringComparison.Ordinal);

        Assert.True(theme > 0, "the head still links the theme stylesheet");
        Assert.True(components > 0, "the head still links the component stylesheet");
        Assert.True(custom > theme, "a layout's own stylesheet comes after the theme's");
        Assert.True(custom > components, "and after the packaged component chrome, so a layout can override both");
    }

    [Fact]
    public void TheRenderer_NotesALayoutBeforeItRendersIt()
    {
        string source = File.ReadAllText(Path.Combine(ProjectRoot(), "SiteBuilder", "Rendering", "UmbfyBlockRenderer.cs"));
        Assert.Contains("RenderedCustomLayouts.Record(html.ViewContext.HttpContext, view.VariantId)", source, StringComparison.Ordinal);
    }

    private static string ProjectRoot()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (!File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return Path.Combine(dir, "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit");
    }
}
