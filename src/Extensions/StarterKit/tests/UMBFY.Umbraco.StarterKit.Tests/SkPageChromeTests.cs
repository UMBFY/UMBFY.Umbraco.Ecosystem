using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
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
}
