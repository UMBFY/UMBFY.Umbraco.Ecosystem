using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Site;
using Umbraco.Cms.Core.Models.PublishedContent;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// The per-page switches for the title banner and the breadcrumbs, on the page's Layout tab. Both are drawn by
/// the Default-On Toggle, so a page saved before they existed stores nothing and renders as it always did.
/// </summary>
public sealed class SkPageChromeTests
{
    private static IPublishedContent Page(params (string Alias, object? Value)[] values) =>
        Fake.Content("umbfyPage", Guid.NewGuid(), values);

    [Fact]
    public void A_page_that_never_met_the_switch_still_shows_its_banner()
    {
        Assert.True(Page().UmbfyShowsPageBanner());
    }

    [Fact]
    public void The_banner_is_hidden_when_the_switch_is_off()
    {
        Assert.False(Page((SiteBuilderAliases.PageBanner, false)).UmbfyShowsPageBanner());
        Assert.True(Page((SiteBuilderAliases.PageBanner, true)).UmbfyShowsPageBanner());
    }

    [Fact]
    public void The_switches_are_separate_aliases_from_the_site_wide_one()
    {
        // The website's own "Show Breadcrumbs" lives on Site Settings; a page must not read or write it.
        Assert.NotEqual(SiteBuilderAliases.ShowBreadcrumbs, SiteBuilderAliases.PageBreadcrumbs);
        Assert.Equal("showPageBanner", SiteBuilderAliases.PageBanner);
        Assert.Equal("showPageBreadcrumbs", SiteBuilderAliases.PageBreadcrumbs);
    }

    [Fact]
    public void Both_switches_sit_on_the_Layout_tab_after_the_page_layout()
    {
        string[] layout = StarterKitComponentSchemaInstaller.PageLayoutTabProperties;

        Assert.Equal(SiteBuilderAliases.PageLayout, layout[0]);
        Assert.Equal(SiteBuilderAliases.PageBanner, layout[1]);
        Assert.Equal(SiteBuilderAliases.PageBreadcrumbs, layout[2]);
    }
    /// <summary>
    /// The two looks added for V1: each step as a button in the theme's shape, and the trail on a raised card,
    /// which is what makes it readable when it sits over a banner photograph. Both parse from the label an
    /// editor picks and from the short form, so a value written by hand or by an import still resolves.
    /// </summary>
    [Theory]
    [InlineData("Buttons", BreadcrumbStyle.Buttons, "umbfy-breadcrumbs--buttons")]
    [InlineData("button", BreadcrumbStyle.Buttons, "umbfy-breadcrumbs--buttons")]
    [InlineData("Floating card", BreadcrumbStyle.Card, "umbfy-breadcrumbs--card")]
    [InlineData("card", BreadcrumbStyle.Card, "umbfy-breadcrumbs--card")]
    [InlineData("something else", BreadcrumbStyle.Simple, "umbfy-breadcrumbs--simple")]
    public void TheBreadcrumbLooks_ParseFromWhatIsStored(string stored, BreadcrumbStyle expected, string expectedClass)
    {
        BreadcrumbStyle style = BreadcrumbChrome.ParseStyle(stored);

        Assert.Equal(expected, style);
        Assert.Equal(expectedClass, new BreadcrumbChrome(BreadcrumbPlacement.AfterHeader, style).StyleClass);
    }

    [Fact]
    public void EveryBreadcrumbLookOffered_HasAClassOfItsOwn()
    {
        string[] classes = SiteBuilderAliases.BreadcrumbStyleLabels
            .Select(label => new BreadcrumbChrome(BreadcrumbPlacement.AfterHeader, BreadcrumbChrome.ParseStyle(label)).StyleClass)
            .ToArray();

        Assert.Equal(classes.Length, classes.Distinct(StringComparer.Ordinal).Count());
    }
    [Theory]
    [InlineData("Plain", PageBannerStyle.Plain)]
    [InlineData("Muted band", PageBannerStyle.Muted)]
    [InlineData("Brand band", PageBannerStyle.Brand)]
    [InlineData("Dark band", PageBannerStyle.Dark)]
    [InlineData("Centred with a rule", PageBannerStyle.Centred)]
    [InlineData("", PageBannerStyle.Plain)]
    [InlineData("something else", PageBannerStyle.Plain)]
    public void ThePageBannerLooks_ParseFromWhatIsStored(string stored, PageBannerStyle expected)
        => Assert.Equal(expected, PageBannerChrome.Parse(stored));

    [Fact]
    public void EveryPageBannerLookOffered_HasAClassOfItsOwn_AndOnlyTheBandsAreDark()
    {
        // The labels are what the site stores, so each has to parse to a style of its own, and each style
        // but Plain has to carry a class the stylesheet knows.
        PageBannerStyle[] styles = [.. SiteBuilderAliases.PageBannerStyleLabels.Select(PageBannerChrome.Parse)];
        Assert.Equal(styles.Length, styles.Distinct().Count());
        Assert.Equal(Enum.GetValues<PageBannerStyle>().Length, styles.Length);

        foreach (PageBannerStyle style in styles)
        {
            string css = new PageBannerChrome(style).StyleClass;
            Assert.Equal(style == PageBannerStyle.Plain, css.Length == 0);
            Assert.Equal(style is PageBannerStyle.Brand or PageBannerStyle.Dark, new PageBannerChrome(style).IsDark);
        }

        Assert.Equal(styles.Length, styles.Select(s => new PageBannerChrome(s).StyleClass).Distinct().Count());
    }
}