using System.Reflection;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Onboarding;
using Umbraco.Cms.Core.Models;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK v1 (#267) Getting Started: the setup checklist rules, block counting and who sees which website.</summary>
public sealed class Sk103GettingStartedTests
{
    private static readonly Guid Home = Guid.NewGuid();
    private static readonly Guid Settings = Guid.NewGuid();
    private static readonly Guid Header = Guid.NewGuid();
    private static readonly Guid Footer = Guid.NewGuid();
    private static readonly Guid Menu = Guid.NewGuid();

    private static WebsiteSetupFacts Complete() => new(
        Home, "Home", HomePublished: true, HomeHasUnpublishedChanges: false, HomeBlockCount: 4,
        Settings, "Acme", HasLogo: true, HasTheme: true, Header, Footer, Menu, MenuItemCount: 5, HasDomain: true);

    private static WebsiteSetupFacts Empty() => new(
        Home, "Home", HomePublished: false, HomeHasUnpublishedChanges: false, HomeBlockCount: 0,
        null, null, HasLogo: false, HasTheme: false, null, null, null, MenuItemCount: 0, HasDomain: false);

    private static WebsiteSetupStep Step(WebsiteSetup site, string id) => site.Steps.Single(s => s.Id == id);

    [Fact]
    public void Steps_AreInTheOrderAWebsiteIsBuilt()
    {
        WebsiteSetup site = WebsiteSetupGuide.Evaluate(Complete());

        Assert.Equal(
            [WebsiteSetupGuide.Branding, WebsiteSetupGuide.Look, WebsiteSetupGuide.Menu, WebsiteSetupGuide.HeaderFooter,
             WebsiteSetupGuide.Homepage, WebsiteSetupGuide.Domain, WebsiteSetupGuide.Publish],
            site.Steps.Select(s => s.Id));
    }

    [Fact]
    public void CompleteWebsite_HasEveryStepDoneAndNoHints()
    {
        WebsiteSetup site = WebsiteSetupGuide.Evaluate(Complete());

        Assert.True(site.IsComplete);
        Assert.Equal(6, site.Required);
        Assert.Equal(6, site.Completed);
        Assert.All(site.Steps, s => Assert.True(s.Done));
        Assert.All(site.Steps, s => Assert.Null(s.Hint));
        Assert.Equal("Acme", site.Name);
    }

    [Fact]
    public void EmptyWebsite_HasNothingDone_AndEveryStepSaysWhy()
    {
        WebsiteSetup site = WebsiteSetupGuide.Evaluate(Empty());

        Assert.False(site.IsComplete);
        Assert.Equal(0, site.Completed);
        Assert.All(site.Steps, s => Assert.False(s.Done));
        Assert.All(site.Steps, s => Assert.False(string.IsNullOrWhiteSpace(s.Hint)));
        Assert.Equal("Home", site.Name);
    }

    [Fact]
    public void Domain_IsOptional_AndDoesNotBlockCompletion()
    {
        WebsiteSetup site = WebsiteSetupGuide.Evaluate(Complete() with { HasDomain = false });

        Assert.True(Step(site, WebsiteSetupGuide.Domain).Optional);
        Assert.False(Step(site, WebsiteSetupGuide.Domain).Done);
        Assert.True(site.IsComplete);
    }

    [Fact]
    public void Branding_NeedsBothNameAndLogo()
    {
        Assert.False(Step(WebsiteSetupGuide.Evaluate(Complete() with { HasLogo = false }), WebsiteSetupGuide.Branding).Done);
        Assert.False(Step(WebsiteSetupGuide.Evaluate(Complete() with { SiteName = "  " }), WebsiteSetupGuide.Branding).Done);
        Assert.Contains("logo", Step(WebsiteSetupGuide.Evaluate(Complete() with { HasLogo = false }), WebsiteSetupGuide.Branding).Hint);
    }

    [Fact]
    public void Menu_IsDone_WithEntries_ManualLinks_OrAutomaticPages()
    {
        WebsiteSetupFacts none = Complete() with { MenuItemCount = 0, ManualMenuLinks = 0, VisibleChildPages = 0 };

        WebsiteSetupStep empty = Step(WebsiteSetupGuide.Evaluate(none), WebsiteSetupGuide.Menu);
        Assert.False(empty.Done);
        Assert.Contains("no visible pages", empty.Hint);
        Assert.Equal(Menu, empty.TargetKey);

        Assert.True(Step(WebsiteSetupGuide.Evaluate(none with { MenuItemCount = 3 }), WebsiteSetupGuide.Menu).Done);
        Assert.True(Step(WebsiteSetupGuide.Evaluate(none with { ManualMenuLinks = 2 }), WebsiteSetupGuide.Menu).Done);
        // An empty Menu is the automatic menu: Home's visible pages (SK-08.10).
        Assert.True(Step(WebsiteSetupGuide.Evaluate(none with { VisibleChildPages = 4 }), WebsiteSetupGuide.Menu).Done);
        Assert.Equal(Settings, Step(WebsiteSetupGuide.Evaluate(none with { MenuKey = null }), WebsiteSetupGuide.Menu).TargetKey);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("{}", 0)]
    [InlineData("[{\"name\":\"About\"},{\"name\":\"Contact\"}]", 2)]
    public void CountArray_CountsLinks(string? json, int expected) =>
        Assert.Equal(expected, WebsiteSetupStatusService.CountArray(json));

    [Theory]
    [InlineData(true, false, "Website Footer")]
    [InlineData(false, true, "Website Header")]
    [InlineData(false, false, "Neither")]
    public void HeaderFooter_NamesWhatIsMissing(bool header, bool footer, string expected)
    {
        WebsiteSetupStep step = Step(
            WebsiteSetupGuide.Evaluate(Complete() with { HeaderKey = header ? Header : null, FooterKey = footer ? Footer : null }),
            WebsiteSetupGuide.HeaderFooter);

        Assert.False(step.Done);
        Assert.Contains(expected, step.Hint);
    }

    [Fact]
    public void Publish_IsNotDone_WhileHomeHasUnpublishedChanges()
    {
        WebsiteSetupStep step = Step(WebsiteSetupGuide.Evaluate(Complete() with { HomeHasUnpublishedChanges = true }), WebsiteSetupGuide.Publish);

        Assert.False(step.Done);
        Assert.Contains("not published yet", step.Hint);
    }

    [Fact]
    public void MissingSettings_PointsSettingsStepsAtHome()
    {
        WebsiteSetup site = WebsiteSetupGuide.Evaluate(Complete() with { SettingsKey = null });

        foreach (string id in new[] { WebsiteSetupGuide.Branding, WebsiteSetupGuide.Look, WebsiteSetupGuide.HeaderFooter })
        {
            WebsiteSetupStep step = Step(site, id);
            Assert.False(step.Done);
            Assert.Equal(Home, step.TargetKey);
            Assert.Contains("no Site Settings", step.Hint);
        }
    }

    [Fact]
    public void Steps_OpenTheRightDocument()
    {
        WebsiteSetup site = WebsiteSetupGuide.Evaluate(Complete());

        Assert.Equal(Settings, Step(site, WebsiteSetupGuide.Branding).TargetKey);
        Assert.Equal(Settings, Step(site, WebsiteSetupGuide.Look).TargetKey);
        Assert.Equal(Home, Step(site, WebsiteSetupGuide.Homepage).TargetKey);
        Assert.Equal(Home, Step(site, WebsiteSetupGuide.Publish).TargetKey);
        Assert.All(site.Steps, s => Assert.Equal(WebsiteSetupTarget.Document, s.Target));
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "Only administrators")]
    public void CreateWebsite_OpensStarterSites(bool canCreate, string? hint)
    {
        WebsiteSetupStep step = WebsiteSetupGuide.CreateWebsite(canCreate);

        Assert.Equal(WebsiteSetupTarget.StarterSites, step.Target);
        Assert.False(step.Done);
        if (hint is null)
        {
            Assert.Null(step.Hint);
        }
        else
        {
            Assert.Contains(hint, step.Hint);
        }
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("not json", 0)]
    [InlineData("[]", 0)]
    [InlineData("{\"layout\":{},\"contentData\":[]}", 0)]
    [InlineData("{\"layout\":{},\"contentData\":[{\"key\":\"a\"},{\"key\":\"b\"}],\"settingsData\":[]}", 2)]
    public void CountBlocks_ReadsContentData(string? json, int expected) =>
        Assert.Equal(expected, WebsiteSetupStatusService.CountBlocks(json));

    [Theory]
    [InlineData(true, null, "-1,1100", true)] // administrators see everything
    [InlineData(false, null, "-1,1100", false)] // no start nodes, nothing
    [InlineData(false, new[] { -1 }, "-1,1100", true)] // content root
    [InlineData(false, new[] { 1100 }, "-1,1100", true)] // the Home itself
    [InlineData(false, new[] { 1200 }, "-1,1100", false)] // another website
    [InlineData(false, new[] { 1150 }, "-1,1100", false)] // a page below Home is not the website
    public void CanSee_FollowsContentStartNodes(bool isAdmin, int[]? startNodes, string path, bool expected) =>
        Assert.Equal(expected, WebsiteSetupAccess.CanSee(isAdmin, startNodes, ContentWithPath(path)));

    private static IContent ContentWithPath(string path)
    {
        IContent proxy = DispatchProxy.Create<IContent, FakeProxyHandler>();
        ((FakeProxyHandler)(object)proxy).Callback = (method, _) => method.Name switch
        {
            "get_Path" => path,
            _ => method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null,
        };
        return proxy;
    }
}
