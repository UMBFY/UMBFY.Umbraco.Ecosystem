using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Web;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Services.Changes;
using Umbraco.Cms.Core.Services.Navigation;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class WebsiteSettingsTests
{
    private static readonly Guid HomeKey = Guid.NewGuid();

    // ------------------------------------------------------------------ resolution chain

    [Fact]
    public void Chain_SiteSettingsWin_ThenHome_ThenGlobalDefaults()
    {
        UmbfySettingsChain chain = Chain(
            settings: [(SiteBuilderAliases.Copyright, "© site"), (SiteBuilderAliases.SiteName, "")],
            home: [(SiteBuilderAliases.SiteName, "Legacy Home Name"), (SiteBuilderAliases.Copyright, "© home")],
            global: [(SiteBuilderAliases.ContactEmail, "agency@example.com"), (SiteBuilderAliases.Copyright, "© global")]);

        Assert.Equal("© site", chain.Text(SiteBuilderAliases.Copyright));
        Assert.Equal("Legacy Home Name", chain.Text(SiteBuilderAliases.SiteName)); // empty on settings → falls through
        Assert.Equal("agency@example.com", chain.Text(SiteBuilderAliases.ContactEmail));
        Assert.Null(chain.Text(SiteBuilderAliases.AnalyticsId));
        Assert.Same(chain.SiteSettings, chain.Source(SiteBuilderAliases.Copyright));
    }

    [Fact]
    public void Chain_EmptyListsFallThrough()
    {
        IPublishedElement column = Fake.Element(SiteBuilderAliases.FooterColumnItem, ("title", "Company"));
        UmbfySettingsChain chain = Chain(
            settings: [(SiteBuilderAliases.FooterColumns, Array.Empty<IPublishedElement>())],
            global: [(SiteBuilderAliases.FooterColumns, new[] { column })]);

        Assert.Single(chain.Elements(SiteBuilderAliases.FooterColumns));
    }

    [Fact]
    public void Chain_Switches_UseTheSitesOwnValue_NotGlobalDefaults()
    {
        UmbfySettingsChain chain = Chain(
            settings: [(SiteBuilderAliases.StickyHeader, false), (SiteBuilderAliases.ShowBreadcrumbs, null)],
            global: [(SiteBuilderAliases.StickyHeader, true), (SiteBuilderAliases.CookieBanner, true)]);

        Assert.False(chain.Bool(SiteBuilderAliases.StickyHeader, defaultValue: true));
        Assert.True(chain.Bool(SiteBuilderAliases.ShowBreadcrumbs, defaultValue: true)); // never saved → default
        Assert.True(chain.Bool(SiteBuilderAliases.CookieBanner)); // the site has no such switch → global decides
    }

    [Fact]
    public void Settings_DomainsAreNeverInheritedFromGlobalDefaults()
    {
        UmbfySiteSettings site = UmbfySiteSettingsService.Create(
            Chain(settings: [(SiteBuilderAliases.SiteName, "Acme")], global: [(SiteBuilderAliases.PrimaryDomain, "www.agency.com")]),
            ["acme.com"]);

        Assert.Null(site.Domains.PrimaryOrigin);
        Assert.Equal("Acme", site.SiteName);
    }

    [Fact]
    public void Settings_ParseContactDetailsAndDomains()
    {
        UmbfySiteSettings site = UmbfySiteSettingsService.Create(
            Chain(settings:
            [
                (SiteBuilderAliases.SiteName, "Acme"),
                (SiteBuilderAliases.PrimaryDomain, "WWW.Acme.com/"),
                (SiteBuilderAliases.StagingDomains, "staging.acme.com\n*.preview.acme.com\n\n  "),
                (SiteBuilderAliases.Address, "1 High Street\r\nLondon\n"),
                (SiteBuilderAliases.Phone, "+44 20 7946 0000"),
            ]),
            ["acme.com", "www.acme.com"]);

        Assert.Equal("https://www.acme.com", site.Domains.PrimaryOrigin);
        Assert.True(site.Domains.RedirectToPrimary); // switch never saved → on
        Assert.Equal(["staging.acme.com", "*.preview.acme.com"], site.Domains.StagingPatterns);
        Assert.Equal(["1 High Street", "London"], site.Contact.Address);
        Assert.Equal("+44 20 7946 0000", site.Contact.Phone);
    }

    // ------------------------------------------------------------------ domains

    [Theory]
    [InlineData("www.example.com", "https://www.example.com")]
    [InlineData("https://www.example.com/", "https://www.example.com")]
    [InlineData("http://localhost:5000", "http://localhost:5000")]
    [InlineData("HTTPS://Example.COM", "https://example.com")]
    [InlineData("https://www.example.com/en", null)]
    [InlineData("https://www.example.com/?a=1", null)]
    [InlineData("ftp://example.com", null)]
    [InlineData("https://user:pw@example.com", null)]
    [InlineData("not a domain", null)]
    [InlineData("", null)]
    public void PrimaryDomain_IsNormalised(string input, string? expected) =>
        Assert.Equal(expected, UmbfySiteDomains.NormalizeOrigin(input));

    [Theory]
    [InlineData("example.com", "example.com", true)]
    [InlineData("example.com", "www.example.com", false)]
    [InlineData("*.example.com", "staging.example.com", true)]
    [InlineData("*.example.com", "a.b.example.com", true)]
    [InlineData("*.example.com", "example.com", false)]
    [InlineData("*.example.com", "badexample.com", false)]
    [InlineData("https://staging.example.com:8443/", "staging.example.com", true)]
    [InlineData("", "example.com", false)]
    public void HostPatterns_Match(string pattern, string host, bool expected) =>
        Assert.Equal(expected, UmbfySiteDomains.HostMatches(pattern, host));

    [Fact]
    public void Staging_IncludesInstallationDefaults_AndSitePatterns()
    {
        UmbfySiteDomains domains = new(null, true, ["staging.acme.com"], []);
        IEnumerable<string> defaults = new StarterKitHostingOptions().EffectiveNonProductionHosts;

        Assert.True(domains.IsStaging("staging.acme.com", defaults));
        Assert.True(domains.IsStaging("acme-prod.azurewebsites.net", defaults));
        Assert.True(domains.IsStaging("localhost", defaults));
        Assert.False(domains.IsStaging("www.acme.com", defaults));
        Assert.False(domains.IsStaging("localhost", new StarterKitHostingOptions { IncludeDefaultNonProductionHosts = false }.EffectiveNonProductionHosts));
    }

    [Theory]
    [InlineData("/about/", "https://www.acme.com/about/")]
    [InlineData("http://acme.com/about/?x=1", "https://www.acme.com/about/?x=1")]
    [InlineData("https://spring.acme.com/offer/", "https://spring.acme.com/offer/")] // campaign domain: untouched
    [InlineData("https://cdn.example.net/logo.svg", "https://cdn.example.net/logo.svg")]
    public void Absolute_MovesSiteUrlsToThePrimaryDomain(string url, string expected)
    {
        UmbfySiteDomains domains = new("https://www.acme.com", true, [], ["acme.com", "www.acme.com"]);
        Assert.Equal(expected, domains.Absolute(url, "http://acme.com"));
    }

    [Fact]
    public void Absolute_WithoutPrimaryDomain_UsesTheRequest()
    {
        Assert.Equal("http://acme.test:5080/about/", UmbfySiteDomains.None.Absolute("/about/", "http://acme.test:5080"));
        Assert.Equal("https://other/x", UmbfySiteDomains.None.Absolute("https://other/x", "http://acme.test"));
    }

    [Fact]
    public void Redirect_SendsOtherSiteDomainsToThePrimary_KeepingPathAndQuery()
    {
        UmbfySiteDomains domains = new("https://www.acme.com", true, [], ["acme.com", "www.acme.com"]);
        Assert.Equal("https://www.acme.com/about/?a=1", domains.RedirectTarget(Request("GET", "acme.com", "/about/", "?a=1"), true, false, false));
    }

    [Theory]
    [InlineData("GET", "www.acme.com", true, false, false, true)]   // already primary
    [InlineData("POST", "acme.com", true, false, false, true)]      // never redirect posts
    [InlineData("GET", "spring.acme.com", false, false, false, true)] // campaign domain on a sub page
    [InlineData("GET", "staging.acme.com", true, true, false, true)] // staging
    [InlineData("GET", "acme.com", true, false, true, true)]        // preview
    [InlineData("HEAD", "acme.com", true, false, false, false)]
    public void Redirect_OnlyWhenSafe(string method, string host, bool onSiteDomain, bool staging, bool preview, bool expectNone)
    {
        UmbfySiteDomains domains = new("https://www.acme.com", true, [], ["acme.com", "www.acme.com"]);
        string? target = domains.RedirectTarget(Request(method, host, "/", ""), onSiteDomain, staging, preview);
        Assert.Equal(expectNone, target is null);
    }

    [Fact]
    public void Redirect_CanBeSwitchedOff()
    {
        UmbfySiteDomains domains = new("https://www.acme.com", false, [], ["acme.com"]);
        Assert.Null(domains.RedirectTarget(Request("GET", "acme.com", "/", ""), true, false, false));
    }

    [Fact]
    public void Robots_OnStaging_DisallowsEverything()
    {
        Assert.Equal("User-agent: *\nDisallow: /\n", SiteEssentialsEndpoints.BuildRobots("https://staging.acme.com", staging: true));
        Assert.Contains("Sitemap: https://www.acme.com/sitemap.xml", SiteEssentialsEndpoints.BuildRobots("https://www.acme.com"));
    }

    // ------------------------------------------------------------------ links between Home and its settings

    [Theory]
    [InlineData("umb://document/6f1b8e4c2b5a4d0e9c3f1a2b3c4d5e6f", "6f1b8e4c-2b5a-4d0e-9c3f-1a2b3c4d5e6f")]
    [InlineData("umb://document/6f1b8e4c2b5a4d0e9c3f1a2b3c4d5e6f,umb://document/00000000000000000000000000000001", "6f1b8e4c-2b5a-4d0e-9c3f-1a2b3c4d5e6f")]
    [InlineData("6f1b8e4c-2b5a-4d0e-9c3f-1a2b3c4d5e6f", "6f1b8e4c-2b5a-4d0e-9c3f-1a2b3c4d5e6f")]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("umb://document/nope", null)]
    public void SettingsLink_IsParsed(string? value, string? expected) =>
        Assert.Equal(expected is null ? null : Guid.Parse(expected), WebsiteSettingsProvisioner.ParseKey(value));

    [Fact]
    public void SettingsLink_RoundTrips()
    {
        Guid key = Guid.NewGuid();
        Assert.Equal(key, WebsiteSettingsProvisioner.ParseKey(WebsiteSettingsProvisioner.Udi(key)));
    }

    [Fact]
    public void ConfigurationProperties_CoverEverythingThatMovedFromHome()
    {
        Assert.Empty(SiteBuilderAliases.LegacyHomeProperties.Except(SiteBuilderAliases.SiteConfigurationProperties));
        Assert.Equal(SiteBuilderAliases.SiteConfigurationProperties.Count, SiteBuilderAliases.SiteConfigurationProperties.Distinct().Count());
    }

    // ------------------------------------------------------------------ contact output

    [Fact]
    public void StructuredData_IsLocalBusinessWithAnAddress_AndSafeInScript()
    {
        UmbfyContactDetails contact = new("hi@acme.com", "+44 1", ["1 High St", "London</script>"], []);
        string json = UmbfyStructuredData.Organization("Acme", "https://www.acme.com/", "https://www.acme.com/logo.svg", contact, ["https://x.com/acme", "javascript:alert(1)"]);

        Assert.Contains("\"@type\":\"LocalBusiness\"", json);
        Assert.Contains("\"streetAddress\":\"1 High St, London\\u003c/script>\"", json);
        Assert.Contains("\"telephone\":\"+44 1\"", json);
        Assert.Contains("\"sameAs\":[\"https://x.com/acme\"]", json);
        Assert.DoesNotContain("javascript", json);
        Assert.DoesNotContain("</script", json);
    }

    [Fact]
    public void StructuredData_IsOrganizationWithoutAnAddress() =>
        Assert.Contains("\"@type\":\"Organization\"", UmbfyStructuredData.Organization("Acme", "https://acme.com/", null, UmbfyContactDetails.Empty, []));

    [Fact]
    public void FooterContact_IsEncoded_WithCallableLinks()
    {
        FooterRenderModel footer = new(
            new Components.Site.BrandIdentity(null, null, "Acme", "Acme", "/"),
            new Components.Site.FooterConfiguration("multi-column", null, null, LinkGroups: []),
            [],
            [],
            null,
            "multi-column",
            "theme",
            "umbfy-component",
            new FooterContact("hi@acme.com", "+44 (0)20 7946 0000", ["1 <b>High</b> St"], ["Mon–Fri 9–5"]));

        string html = new FoundationMarkupRenderer().RenderFooter(footer);
        Assert.Contains("href=\"tel:+4402079460000\"", html);
        Assert.Contains("href=\"mailto:hi@acme.com\"", html);
        Assert.Contains("1 &lt;b&gt;High&lt;/b&gt; St", html);
        Assert.Contains("umbfy-footer__hours", html);
    }

    [Fact]
    public void Eviction_PageChange_EvictsOnlyItsSite()
    {
        Guid page = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        UmbfyOutputCacheEvictionHandler handler = Eviction(homes: [HomeKey, other], ancestors: new() { [page] = [HomeKey] });

        Assert.Equal([HomeKey], handler.SitesAffected([Payload(page)]));
        Assert.Equal([other], handler.SitesAffected([Payload(other)])); // a Home itself
    }

    [Fact]
    public void Eviction_EverythingElse_EvictsAllSites()
    {
        Guid page = Guid.NewGuid();
        Guid settings = Guid.NewGuid();
        UmbfyOutputCacheEvictionHandler handler = Eviction(homes: [HomeKey], ancestors: new() { [page] = [HomeKey], [settings] = [] });

        Assert.Null(handler.SitesAffected([Payload(settings)]));                                   // Website Settings / Global Defaults
        Assert.Null(handler.SitesAffected([Payload(page, TreeChangeTypes.RefreshBranch)]));         // publish with descendants, moves
        Assert.Null(handler.SitesAffected([Payload(page, TreeChangeTypes.Remove)]));                // deletes
        Assert.Null(handler.SitesAffected([Payload(Guid.NewGuid())]));                              // unknown node
        Assert.Null(handler.SitesAffected([Payload(page), Payload(settings)]));                     // any one forces all
    }

    [Fact]
    public void OutputCache_SiteTag_IsStablePerSite() =>
        Assert.Equal("umbfy-site:" + HomeKey.ToString("N"), UmbfyOutputCachePolicy.SiteTag(HomeKey));

    // ------------------------------------------------------------------ helpers

    private static ContentCacheRefresher.JsonPayload Payload(Guid key, TreeChangeTypes change = TreeChangeTypes.RefreshNode) =>
        new() { Id = 1, Key = key, ChangeTypes = change };

    private static UmbfyOutputCacheEvictionHandler Eviction(Guid[] homes, Dictionary<Guid, Guid[]> ancestors)
    {
        IDocumentNavigationQueryService navigation = FakeNavigation.Create(homes, ancestors);
        ServiceProvider services = new ServiceCollection().AddSingleton(navigation).BuildServiceProvider();
        return new UmbfyOutputCacheEvictionHandler(services, NullLogger<UmbfyOutputCacheEvictionHandler>.Instance);
    }

    private static UmbfySettingsChain Chain(
        (string, object?)[]? settings = null,
        (string, object?)[]? home = null,
        (string, object?)[]? global = null) =>
        new(
            Fake.Content(SiteBuilderAliases.HomeDocumentType, HomeKey, home ?? []),
            settings is null ? null : Fake.Content(SiteBuilderAliases.SiteSettingsDocumentType, Guid.NewGuid(), settings),
            global is null ? null : Fake.Content(SiteBuilderAliases.GlobalSettingsDocumentType, Guid.NewGuid(), global));

    private static HttpRequest Request(string method, string host, string path, string query)
    {
        DefaultHttpContext http = new();
        http.Request.Method = method;
        http.Request.Host = new HostString(host);
        http.Request.Path = path;
        http.Request.QueryString = new QueryString(query);
        return http.Request;
    }
}
