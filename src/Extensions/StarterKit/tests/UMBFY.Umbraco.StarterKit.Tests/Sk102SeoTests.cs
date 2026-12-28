using System.Reflection;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Licensing;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Seo;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Site;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Web;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.102: XML sitemap and Site Map block (one set of rules, a switch for each), and the page's schema.org graph.
/// </summary>
public sealed class Sk102SeoTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());

    // ------------------------------------------------------------------ which pages are listed

    [Theory]
    [InlineData(false, false, false, true, true)]
    [InlineData(true, false, false, false, false)] // Hide From Search Engines: out of both
    [InlineData(false, true, false, false, true)] // Hide From XML Sitemap only
    [InlineData(false, false, true, true, false)] // Hide From Site Map Page only
    [InlineData(false, true, true, false, false)]
    public void EachSitemap_HasItsOwnSwitch(bool noIndex, bool hideXml, bool hideHtml, bool inXml, bool inHtml)
    {
        var page = Fake.Element(
            SiteBuilderAliases.PageDocumentType,
            (SiteBuilderAliases.NoIndex, noIndex),
            (SiteBuilderAliases.HideFromXmlSitemap, hideXml ? 1 : 0),
            (SiteBuilderAliases.HideFromHtmlSitemap, hideHtml ? "1" : "0"));

        Assert.Equal(inXml, UmbfySitemapRules.Lists(UmbfySitemapKind.Xml, page));
        Assert.Equal(inHtml, UmbfySitemapRules.Lists(UmbfySitemapKind.Html, page));
    }

    [Theory]
    [InlineData(false, false, true, true)]
    [InlineData(true, false, true, false)] // a section kept out of search: listed only where the editor chose it
    [InlineData(false, true, false, false)] // Hide From Site Map Page: out everywhere, chosen or not
    [InlineData(true, true, false, false)]
    public void AChosenStartPage_ListsItsSection_EvenWhenKeptOutOfSearch(bool noIndex, bool hideHtml, bool inChosen, bool inWholeSite)
    {
        // Picking the Component Showcase, which is kept out of search engines, emptied the block, so it hid itself
        // and the editor saw nothing at all on the live page.
        var page = Fake.Element(
            SiteBuilderAliases.PageDocumentType,
            (SiteBuilderAliases.NoIndex, noIndex),
            (SiteBuilderAliases.HideFromHtmlSitemap, hideHtml ? "1" : "0"));

        Assert.Equal(inChosen, UmbfySitemapRules.Lists(UmbfySitemapKind.Html, page, chosenBranch: true));
        Assert.Equal(inWholeSite, UmbfySitemapRules.Lists(UmbfySitemapKind.Html, page));
    }

    [Fact]
    public void TheXmlSitemap_NeverListsAPageKeptOutOfSearch_WhateverTheBlockChose()
    {
        var page = Fake.Element(SiteBuilderAliases.PageDocumentType, (SiteBuilderAliases.NoIndex, true));
        Assert.False(UmbfySitemapRules.Lists(UmbfySitemapKind.Xml, page, chosenBranch: true));
    }

    [Fact]
    public void PagesWithoutTheSwitches_AreListed() =>
        Assert.True(UmbfySitemapRules.Lists(UmbfySitemapKind.Html, Fake.Element(SiteBuilderAliases.PageDocumentType)));

    [Fact]
    public void MemberOnlyBranches_AreLeftOut()
    {
        HashSet<int> protectedIds = [1060];
        Assert.True(UmbfySitemapRules.IsProtected("-1,1050,1060", protectedIds));
        Assert.True(UmbfySitemapRules.IsProtected("-1,1050,1060,1075", protectedIds));
        Assert.False(UmbfySitemapRules.IsProtected("-1,1050,10600", protectedIds));
        Assert.False(UmbfySitemapRules.IsProtected("-1,1050", new HashSet<int>()));
    }

    [Fact]
    public void XmlSitemap_IsWellFormedAndEncoded()
    {
        UmbfySitemapPage child = new(Guid.NewGuid(), "B & C", "https://example.com/b?x=1&y=2", new DateTime(2026, 5, 4, 0, 0, 0, DateTimeKind.Utc), null, []);
        UmbfySitemapPage home = new(Guid.NewGuid(), "Home", "https://example.com/", null, null, [child]);

        string xml = SiteEssentialsEndpoints.BuildSitemap(home.Flatten().Select(p => (p.Url, p.Modified)));

        Assert.Equal(["https://example.com/", "https://example.com/b?x=1&y=2"], home.Flatten().Select(p => p.Url));
        Assert.Contains("<loc>https://example.com/b?x=1&amp;y=2</loc>", xml, StringComparison.Ordinal);
        Assert.Contains("<lastmod>2026-05-04</lastmod>", xml, StringComparison.Ordinal);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?>", xml, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ Site Map block

    private static string RenderSiteMap(SiteMapContent content, string variant = "tree") =>
        Renderer.RenderSiteMap(new(content, variant, StarterKitConstants.DefaultThemeId,
            "umbfy-block umbfy-component umbfy-component--site-map umbfy-component--variant-" + variant));

    private static readonly SiteMapLink[] Tree =
    [
        new("Services", "/services/", "What we do.",
        [
            new("Design", "/services/design/", null, []),
            new("Build <fast>", "/services/build/", null, []),
        ]),
        new("About", "/about/", "Who we are.", []),
    ];

    [Fact]
    public void SiteMap_IsALabelledNavOfNestedLists_AndEncoded()
    {
        string html = RenderSiteMap(new SiteMapContent("All pages", Tree));

        Assert.Contains("<nav class=\"umbfy-site-map__nav\" aria-label=\"All pages\">", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-site-map__list--level-1", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-site-map__list--level-2", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/services/design/\"", html, StringComparison.Ordinal);
        Assert.Contains("Build &lt;fast&gt;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<fast>", html, StringComparison.Ordinal);
        // Descriptions only when asked for.
        Assert.DoesNotContain("What we do.", html, StringComparison.Ordinal);
        Assert.Contains("What we do.", RenderSiteMap(new SiteMapContent("All pages", Tree, ShowDescriptions: true)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "tree")]
    [InlineData("Nested List", "tree")]
    [InlineData("Sections in Columns", "sections")]
    [InlineData("columns", "sections")]
    [InlineData("Inline Links", "inline")]
    [InlineData("bogus", "tree")]
    public void SiteMap_Variants(string? input, string expected)
    {
        Assert.Equal(expected, SiteMapLayout.Normalize(input));
        Assert.Contains("umbfy-site-map--" + expected, RenderSiteMap(new SiteMapContent("Pages", Tree), expected), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData("1", 1)]
    [InlineData("4", 4)]
    [InlineData("all", SiteMapLayout.MaxDepth)]
    [InlineData("99", SiteMapLayout.MaxDepth)]
    [InlineData("0", 1)]
    [InlineData("x", 3)]
    public void SiteMap_Depth(string? input, int expected) => Assert.Equal(expected, SiteMapLayout.Depth(input));

    [Fact]
    public void SiteMap_WithoutPages_ExplainsWhy_AndFallsBackToADefaultLabel()
    {
        Assert.Contains("no pages to list yet", RenderSiteMap(new SiteMapContent("", [], Preview: true)), StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Site map\"", RenderSiteMap(new SiteMapContent("", Tree)), StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ structured data graph

    private static UmbfyStructuredSite Site(
        UmbfyStructuredPage? page = null,
        IReadOnlyList<(string, string)>? crumbs = null,
        string? search = null,
        UmbfyStructuredArticle? article = null,
        IReadOnlyList<JsonObject>? extra = null) =>
        new(
            "https://www.acme.com/",
            "Acme",
            "https://www.acme.com/logo.svg",
            new UmbfyContactDetails("hi@acme.com", "+44 1", ["1 High St"], []),
            ["https://x.com/acme"],
            page ?? new UmbfyStructuredPage("https://www.acme.com/about/", "About | Acme", "Who we are.", null, "AboutPage", "en-GB", null, new DateTime(2026, 5, 4, 10, 0, 0, DateTimeKind.Utc), false),
            crumbs ?? [("Home", "https://www.acme.com/"), ("About", "https://www.acme.com/about/")],
            search,
            article,
            extra);

    private static JsonArray Graph(UmbfyStructuredSite site)
    {
        JsonObject root = JsonNode.Parse(UmbfyStructuredDataGraph.Build(site))!.AsObject();
        Assert.Equal("https://schema.org", (string?)root["@context"]);
        return root["@graph"]!.AsArray();
    }

    private static JsonObject Node(JsonArray graph, string type) =>
        graph.OfType<JsonObject>().Single(n => (string?)n["@type"] == type);

    [Fact]
    public void Graph_LinksOrganizationWebsitePageAndBreadcrumbs()
    {
        JsonArray graph = Graph(Site());

        JsonObject organization = Node(graph, "LocalBusiness");
        JsonObject website = Node(graph, "WebSite");
        JsonObject page = Node(graph, "AboutPage");
        JsonObject crumbs = Node(graph, "BreadcrumbList");

        Assert.Equal("https://www.acme.com/#organization", (string?)organization["@id"]);
        Assert.Equal("https://www.acme.com/#website", (string?)website["@id"]);
        Assert.Equal("https://www.acme.com/#organization", (string?)website["publisher"]!["@id"]);
        Assert.Equal("https://www.acme.com/#website", (string?)page["isPartOf"]!["@id"]);
        Assert.Equal("https://www.acme.com/about/#breadcrumb", (string?)page["breadcrumb"]!["@id"]);
        Assert.Equal("https://www.acme.com/about/#breadcrumb", (string?)crumbs["@id"]);
        Assert.Equal("en-GB", (string?)page["inLanguage"]);
        Assert.Equal("2026-05-04T10:00:00Z", (string?)page["dateModified"]);
        Assert.Equal(2, crumbs["itemListElement"]!.AsArray().Count);
        Assert.Equal("https://www.acme.com/about/", (string?)crumbs["itemListElement"]![1]!["item"]);
        Assert.Null(website["potentialAction"]);
        Assert.Null(page["about"]);
    }

    [Fact]
    public void Graph_HomeIsAboutTheOrganization_AndSearchAddsASearchAction()
    {
        UmbfyStructuredPage home = new("https://www.acme.com/", "Acme", null, "https://www.acme.com/og.jpg", "WebPage", "en", null, null, true);
        JsonArray graph = Graph(Site(home, crumbs: [], search: "https://www.acme.com/search/"));

        JsonObject page = Node(graph, "WebPage");
        Assert.Equal("https://www.acme.com/#organization", (string?)page["about"]!["@id"]);
        Assert.Equal("https://www.acme.com/og.jpg", (string?)page["primaryImageOfPage"]!["url"]);
        Assert.DoesNotContain(graph.OfType<JsonObject>(), n => (string?)n["@type"] == "BreadcrumbList");
        Assert.Equal(
            "https://www.acme.com/search/?q={search_term_string}",
            (string?)Node(graph, "WebSite")["potentialAction"]!["target"]!["urlTemplate"]);
    }

    [Fact]
    public void Graph_ArticlePages_DescribeTheArticle()
    {
        JsonArray graph = Graph(Site(article: new UmbfyStructuredArticle(new string('x', 150), "Sum", "Ann", new DateTime(2026, 2, 3), null, "https://www.acme.com/a.jpg")));

        JsonObject article = Node(graph, "Article");
        Assert.Equal(110, ((string?)article["headline"])!.Length);
        Assert.Equal("Ann", (string?)article["author"]!["name"]);
        Assert.Equal("2026-02-03", (string?)article["datePublished"]);
        Assert.Equal("https://www.acme.com/#organization", (string?)article["publisher"]!["@id"]);
        Assert.Equal("https://www.acme.com/about/#article", (string?)Node(graph, "AboutPage")["mainEntity"]!["@id"]);

        // No author: the organisation wrote it.
        JsonObject anonymous = Node(Graph(Site(article: new UmbfyStructuredArticle("Hi", null, null, null, null, null))), "Article");
        Assert.Equal("https://www.acme.com/#organization", (string?)anonymous["author"]!["@id"]);
    }

    [Fact]
    public void Graph_IsSafeInsideAScriptElement()
    {
        UmbfyStructuredPage page = new("https://www.acme.com/x/", "</script><script>alert(1)</script>", "<!-- x", null, "WebPage", "en", null, null, false);
        string json = UmbfyStructuredDataGraph.Build(Site(page));

        Assert.DoesNotContain("<", json, StringComparison.Ordinal);
        Assert.Contains("\\u003c/script>", json, StringComparison.Ordinal);
        Assert.Equal("</script><script>alert(1)</script>", (string?)Node(JsonNode.Parse(json)!["@graph"]!.AsArray(), "WebPage")["name"]);
    }

    [Theory]
    [InlineData(null, "WebPage")]
    [InlineData("auto", "WebPage")]
    [InlineData("ContactPage", "ContactPage")]
    [InlineData("collectionpage", "CollectionPage")]
    [InlineData("FAQPage", "WebPage")] // the FAQ block marks itself up; never two FAQPage items
    [InlineData("Organization", "WebPage")]
    public void PageType_IsAnAllowedPageType(string? choice, string expected) =>
        Assert.Equal(expected, UmbfyStructuredDataGraph.PageType(choice));

    // ------------------------------------------------------------------ Extra Structured Data

    [Fact]
    public void Extra_AcceptsObjectsListsGraphsAndPastedScripts()
    {
        Assert.Single(UmbfyExtraStructuredData.Parse("{\"@context\":\"https://schema.org\",\"@type\":\"Event\",\"name\":\"Launch\"}").Nodes);
        Assert.Equal(2, UmbfyExtraStructuredData.Parse("[{\"@type\":\"Event\"},{\"@type\":[\"Product\",\"Thing\"]}]").Nodes.Count);
        Assert.Equal(2, UmbfyExtraStructuredData.Parse("{\"@graph\":[{\"@type\":\"Event\"},{\"@type\":\"Course\"}]}").Nodes.Count);

        (IReadOnlyList<JsonObject> nodes, string? error) = UmbfyExtraStructuredData.Parse(
            "<script type=\"application/ld+json\">\n{\"@context\":\"https://schema.org\",\"@type\":\"Event\",\"name\":\"</script>\"}\n</script>");
        Assert.Null(error);
        JsonObject node = Assert.Single(nodes);
        Assert.Null(node["@context"]); // the page's graph declares it

        string json = UmbfyStructuredDataGraph.Build(Site(extra: nodes));
        Assert.Contains("\"@type\":\"Event\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("</script", json, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\"@type\":", "not valid JSON")]
    [InlineData("{\"name\":\"x\"}", "needs an \"@type\"")]
    [InlineData("[1,2]", "needs an \"@type\"")]
    [InlineData("\"text\"", "needs a JSON object")]
    [InlineData("{\"@type\":\"  \"}", "needs an \"@type\"")]
    public void Extra_RejectsWhatIsNotJsonLd(string value, string reason)
    {
        (IReadOnlyList<JsonObject> nodes, string? error) = UmbfyExtraStructuredData.Parse(value);
        Assert.Empty(nodes);
        Assert.Contains(reason, error, StringComparison.Ordinal);
    }

    [Fact]
    public void Extra_EmptyIsFine_AndTooLongIsRefused()
    {
        Assert.Equal((0, (string?)null), (UmbfyExtraStructuredData.Parse("  ").Nodes.Count, UmbfyExtraStructuredData.Parse("  ").Error));
        string big = "{\"@type\":\"Event\",\"name\":\"" + new string('x', UmbfyExtraStructuredData.MaxLength) + "\"}";
        Assert.Contains("longer than", UmbfyExtraStructuredData.Parse(big).Error, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ schema, licensing, kits

    [Fact]
    public void Schema_Licensing_Kits_FollowTheComponentConventions()
    {
        Type installer = typeof(StarterKitComponentSchemaInstaller);
        T Field<T>(string name) => (T)installer.GetField(name, BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

        Assert.Contains(ComponentSchemaAliases.SiteMapContentKey, Field<Guid[]>("HeadingCompositionTargets"));
        Assert.Contains(ComponentSchemaAliases.SiteMapContentKey, Field<Guid[]>("HeadingEditorElements"));
        Assert.Contains(ComponentSchemaAliases.SiteMapSettingsKey, Field<Guid[]>("ChromeCompositionTargets"));
        (Guid Element, string[] ContentOrder) tab = Assert.Single(
            Field<(Guid Element, string[] ContentOrder)[]>("ContentTabLayouts"),
            t => t.Element == ComponentSchemaAliases.SiteMapContentKey);
        Assert.Equal("heading", tab.ContentOrder[0]);
        Assert.Equal("buttons", tab.ContentOrder[^1]);
        Assert.Contains(StarterKitComponentSchemaInstaller.ComponentSettings, c => c.ComponentId == StarterKitConstants.SiteMapComponentId);
        Assert.Contains(SiteMapComponent.Instance, MarketingComponentRegistration.All);
        Assert.Equal(SiteMapLayout.Variants, SiteMapComponent.Instance.SupportedVariants.Select(v => v.Id));

        // A Basic: every plan (and no plan) has the Site Map.
        UmbfyFeature feature = Assert.Single(UmbfyFeatureCatalog.All, f => f.Key == StarterKitConstants.SiteMapComponentId);
        Assert.True(feature.Core);
        Assert.True(UmbfyEntitlements.Free.AllowsElement(ComponentSchemaAliases.SiteMapContent));

        Assert.Equal(ComponentSchemaAliases.SiteMapContent, BlueprintValueConverter.BlockTypes["siteMap"]);
        Assert.Contains(SiteBuilderAliases.StructuredDataEnabled, StarterKitComponentSchemaInstaller.SiteConfigurationTabs.Single(t => t.Alias == "site").Properties);
        Assert.Contains(SiteBuilderAliases.SearchResultsPage, StarterKitComponentSchemaInstaller.SiteConfigurationTabs.Single(t => t.Alias == "site").Properties);
    }

    [Fact]
    public void PageTypeChoices_MatchTheGraph_AndOfferNoFaqPage()
    {
        string[] ids = StarterKitComponentSchemaInstaller.StructuredDataTypeItems.Split(',').Select(i => i.Split('|')[0]).ToArray();
        Assert.Equal(UmbfyStructuredDataGraph.PageTypes.Select(t => t.Id), ids);
        Assert.Equal("auto", ids[0]);
        Assert.DoesNotContain("FAQPage", ids);
        Assert.All(StarterKitComponentSchemaInstaller.StructuredDataTypeItems.Split(','), i => Assert.Equal(2, i.Split('|').Length));
    }

    [Fact]
    public void AChosenStartPage_IsListedWithThePagesBelowIt()
    {
        // The defect: the block listed only the pages BELOW the start page, so an editor who picked a page
        // with no sub-pages — most pages — got an empty block. An explicit choice is now listed itself; the
        // default start (the home page) still is not.
        string mapper = File.ReadAllText(Path.Combine(
            SourceRoot(),
            "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/SiteBuilder/Rendering/ComponentBlockMappers.cs"));
        string sitemap = mapper[mapper.IndexOf("private IReadOnlyList<SiteMapLink> SiteMapPages", StringComparison.Ordinal)..];
        sitemap = sitemap[..sitemap.IndexOf("static SiteMapLink Link", StringComparison.Ordinal)];
        Assert.Contains("IPublishedContent? chosen = PublishedValues.Content(block, \"startPage\")", sitemap, StringComparison.Ordinal);
        Assert.Contains("IncludeRoot: chosen is not null", sitemap, StringComparison.Ordinal);
        Assert.DoesNotContain("IncludeRoot: false", sitemap, StringComparison.Ordinal);
        // The chosen section is listed even where it is kept out of search engines.
        Assert.Contains("ChosenBranch: chosen is not null", sitemap, StringComparison.Ordinal);

        // And the editor is told so, on a new install and on an upgrade.
        Assert.Equal(
            "List this page and the pages below it, including pages kept out of search engines; a page's own " +
            "\"Hide From Site Map Page\" still leaves it out. Leave empty to list the whole website.",
            StarterKitComponentSchemaInstaller.SiteMapStartHelp);
        (_, IReadOnlyDictionary<string, (string Name, string Description)> labels) =
            StarterKitComponentSchemaInstaller.ContentLabels.Single(l => l.ElementKey == ComponentSchemaAliases.SiteMapContentKey);
        Assert.Equal(StarterKitComponentSchemaInstaller.SiteMapStartHelp, labels["startPage"].Description);
    }

    private static string SourceRoot()
    {
        string dir = Path.GetDirectoryName(typeof(Sk102SeoTests).Assembly.Location)!;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir!;
    }

    [Fact]
    public void BlankKit_HasASiteMapPage()
    {
        StarterSiteBlueprint blank = new EmbeddedStarterSiteCatalog().Find("blank")!;
        Assert.Contains(blank.Home.SelfAndDescendants(), p => p.Ref == "site-map" && p.Blocks.OfType<JsonObject>().Any(b => (string?)b["type"] == "siteMap"));
    }

    [Theory]
    [InlineData(null, "Services", "What we do", false, "What we do | Acme")]
    [InlineData("  ", "Services", "Services", false, "Services | Acme")]
    [InlineData("Services", "Services", "What we do", false, "Services | Acme")]
    [InlineData("services ", "Services", "Services", false, "services | Acme")]
    [InlineData("Bike repair in Pune", "Services", "Services", false, "Bike repair in Pune")]
    [InlineData(null, "Home", "Home", true, "Acme")]
    [InlineData("Home", "Home", "Home", true, "Acme")]
    [InlineData("Acme, bikes for everyone", "Home", "Home", true, "Acme, bikes for everyone")]
    public void PageTitle_AddsTheSiteName_UnlessAnEditorWroteATitle(
        string? metaTitle, string pageName, string navigationLabel, bool isHome, string expected) =>
        Assert.Equal(expected, UmbfySiteContextFactory.PageTitle(metaTitle, pageName, navigationLabel, "Acme", isHome));
}
