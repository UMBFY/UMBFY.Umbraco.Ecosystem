using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Site;
using Umbraco.Cms.Core.Models.PublishedContent;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.8: a Header or Footer node chosen as the website's header/footer is used on every page.</summary>
public sealed class WebsiteLayoutSourceTests
{
    private static readonly IPublishedContent Home = Fake.Content(SiteBuilderAliases.HomeDocumentType, Guid.NewGuid());

    private static IPublishedContent Header(string variant) =>
        Fake.Content(SiteBuilderAliases.HeaderDocumentType, Guid.NewGuid(), (SiteBuilderAliases.HeaderVariant, variant));

    private static IPublishedContent Footer(string variant) =>
        Fake.Content(SiteBuilderAliases.FooterDocumentType, Guid.NewGuid(), (SiteBuilderAliases.FooterVariant, variant));

    private static IPublishedContent Settings(params (string Alias, object? Value)[] values) =>
        Fake.Content(SiteBuilderAliases.SiteSettingsDocumentType, Guid.NewGuid(), values);

    private static IPublishedContent Global(params (string Alias, object? Value)[] values) =>
        Fake.Content(SiteBuilderAliases.GlobalSettingsDocumentType, Guid.NewGuid(), values);

    [Fact]
    public void WebsiteHeader_OnTheSiteSettings_IsTheHeaderOfEveryPage()
    {
        UmbfySettingsChain site = new(Home, Settings((SiteBuilderAliases.WebsiteHeader, Header("centered")), (SiteBuilderAliases.HeaderVariant, "standard")), Global());
        UmbfySettingsChain? source = UmbfySiteContextFactory.WebsiteSource(site, Home, SiteBuilderAliases.WebsiteHeader, SiteBuilderAliases.HeaderDocumentType);
        Assert.NotNull(source);
        Assert.Equal("centered", source.Text(SiteBuilderAliases.HeaderVariant));
    }

    [Fact]
    public void WebsiteHeader_ReadsOnlyTheChosenNode_NotTheSiteFields()
    {
        // A Header node that leaves a field empty does not fall back to the site's own header fields.
        UmbfySettingsChain site = new(Home, Settings((SiteBuilderAliases.WebsiteHeader, Header("split")), (SiteBuilderAliases.StickyHeader, true), (SiteBuilderAliases.UtilityBar, true)), Global());
        UmbfySettingsChain source = UmbfySiteContextFactory.WebsiteSource(site, Home, SiteBuilderAliases.WebsiteHeader, SiteBuilderAliases.HeaderDocumentType)!;
        Assert.Null(source.Source(SiteBuilderAliases.UtilityBar));
    }

    [Fact]
    public void WebsiteFooter_FallsBackToGlobalDefaults_WhenTheSiteChoosesNone()
    {
        UmbfySettingsChain site = new(Home, Settings(), Global((SiteBuilderAliases.WebsiteFooter, Footer("minimal"))));
        UmbfySettingsChain? source = UmbfySiteContextFactory.WebsiteSource(site, Home, SiteBuilderAliases.WebsiteFooter, SiteBuilderAliases.FooterDocumentType);
        Assert.Equal("minimal", source?.Text(SiteBuilderAliases.FooterVariant));
    }

    [Fact]
    public void NothingChosen_OrTheWrongType_UsesTheSiteFields()
    {
        UmbfySettingsChain none = new(Home, Settings(), Global());
        Assert.Null(UmbfySiteContextFactory.WebsiteSource(none, Home, SiteBuilderAliases.WebsiteHeader, SiteBuilderAliases.HeaderDocumentType));

        // A Footer picked where a Header belongs (e.g. an edited picker) is ignored rather than rendered as a header.
        UmbfySettingsChain wrong = new(Home, Settings((SiteBuilderAliases.WebsiteHeader, Footer("minimal"))), Global());
        Assert.Null(UmbfySiteContextFactory.WebsiteSource(wrong, Home, SiteBuilderAliases.WebsiteHeader, SiteBuilderAliases.HeaderDocumentType));
    }

    [Fact]
    public void WebsitePickers_AreSiteConfiguration_AndTheSchemaVersionMoved()
    {
        Assert.Contains(SiteBuilderAliases.WebsiteHeader, SiteBuilderAliases.SiteConfigurationProperties);
        Assert.Contains(SiteBuilderAliases.WebsiteFooter, SiteBuilderAliases.SiteConfigurationProperties);
        Assert.DoesNotContain(SiteBuilderAliases.WebsiteHeader, SiteBuilderAliases.HeaderProperties);
        Assert.DoesNotContain(SiteBuilderAliases.WebsiteFooter, SiteBuilderAliases.FooterProperties);
        Assert.Equal("starter-kit-site-builder-v36", SiteBuilderAliases.SchemaVersion);
    }
}
