using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.Components.Tracking;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.6 Footer Builder: the Footer Layout grid, row/item markup, choices and "Start from this style".</summary>
public sealed class FooterBuilderTests
{
    private static readonly UmbfyLinkResolver Links = new();

    private static UmbfyLink Link(string label, string url) => Links.Resolve(new UmbfyLinkInput(label, Url: url));

    private static FooterRenderModel Footer(FooterDesign? design = null) => new(
        new BrandIdentity("/media/logo.svg", "/media/logo-inverse.svg", "Acme", "Acme", "/"),
        new FooterConfiguration("simple", null, null, LinkGroups: []),
        [],
        [new ResolvedSocialLink("x", Link("X", "https://x.com/acme"), "X", null, ComponentTrackingMetadata.Disabled)],
        "© 2026 Acme",
        "simple",
        "theme",
        "umbfy-component umbfy-component--footer",
        new FooterContact("hello@acme.test", "+44 20 7946 0000", ["1 High Street"], ["Mon–Fri 9–5"]),
        null,
        [Link("Privacy", "/privacy/")],
        design);

    private static FooterItemFrame Frame(string kind, string align = "start") =>
        new($"umbfy-footer-item umbfy-footer-{kind} umbfy-footer-item--{align}", Footer());

    // ------------------------------------------------------------------ schema

    [Fact]
    public void FooterLayout_IsAFooterProperty_AndTheSchemaVersionMoved()
    {
        Assert.Contains(FooterBuilderAliases.FooterLayout, SiteBuilderAliases.FooterProperties);
        Assert.Contains(FooterBuilderAliases.FooterLayout, SiteBuilderAliases.SiteConfigurationProperties);
        Assert.Equal("starter-kit-site-builder-v21", SiteBuilderAliases.SchemaVersion);
    }

    [Fact]
    public void FooterBuilderKeys_AreUnique_AndNeverCollideWithOtherPackageKeys()
    {
        Guid[] keys = typeof(FooterBuilderAliases).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(Guid)).Select(f => (Guid)f.GetValue(null)!).ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.All(keys, k => Assert.StartsWith("a1000001-6666-", k.ToString(), StringComparison.Ordinal));
        Guid[] others = typeof(SiteBuilderAliases).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(Guid)).Select(f => (Guid)f.GetValue(null)!).ToArray();
        Assert.Empty(keys.Intersect(others));
    }

    [Fact]
    public void FooterGrid_HasRowsAtTheRoot_AndOnlyFooterItemsInTheirColumns()
    {
        IDictionary<string, object> config = FooterGridLayout.BuildConfiguration(null);
        JsonObject[] blocks = ((JsonArray)config["blocks"]).OfType<JsonObject>().ToArray();

        JsonObject row = Assert.Single(blocks, b => (string?)b["contentElementTypeKey"] == FooterBuilderAliases.RowKey.ToString());
        Assert.True((bool)row["allowAtRoot"]!);
        Assert.False((bool)row["allowInAreas"]!);
        JsonObject[] areas = ((JsonArray)row["areas"]!).OfType<JsonObject>().ToArray();
        Assert.Equal(FooterBuilderAliases.ColumnAreas, areas.Select(a => (string)a["alias"]!).ToArray());
        foreach (JsonObject area in areas)
        {
            string[] allowed = ((JsonArray)area["specifiedAllowance"]!).Select(a => (string)a!["elementTypeKey"]!).ToArray();
            Assert.Equal(FooterGridLayout.ItemKeys.Select(k => k.ToString()), allowed);
        }

        // Items (and the newsletter) only live inside a row, so a footer never grows a stray block.
        foreach (JsonObject item in blocks.Where(b => b != row))
        {
            Assert.False((bool)item["allowAtRoot"]!);
            Assert.True((bool)item["allowInAreas"]!);
        }

        Assert.Contains(blocks, b => (string?)b["contentElementTypeKey"] == SiteBuilderAliases.NewsletterBlockKey.ToString());
        Assert.DoesNotContain(blocks, b => (string?)b["contentElementTypeKey"] == Components.Schema.ComponentSchemaAliases.HeroContentKey.ToString());
    }

    [Fact]
    public void FooterGrid_KeepsBlocksAnAgencyAddedItself_AndIsStable()
    {
        JsonObject custom = new() { ["contentElementTypeKey"] = Guid.NewGuid().ToString(), ["label"] = "Agency badge" };
        Dictionary<string, object> existing = new() { ["blocks"] = new JsonArray(custom) };
        IDictionary<string, object> config = FooterGridLayout.BuildConfiguration(existing);
        Assert.Contains(((JsonArray)config["blocks"]).OfType<JsonObject>(), b => (string?)b["label"] == "Agency badge");
        Assert.True(FooterGridLayout.IsEquivalent(config, FooterGridLayout.BuildConfiguration(config)));
    }

    [Fact]
    public void FooterGrid_KeepsABlockAnAgencyAllowedInTheRowColumns()
    {
        string own = Guid.NewGuid().ToString();
        IDictionary<string, object> config = FooterGridLayout.BuildConfiguration(null);
        JsonObject row = ((JsonArray)config["blocks"]).OfType<JsonObject>().First(b => (string?)b["contentElementTypeKey"] == FooterBuilderAliases.RowKey.ToString());
        ((JsonArray)((JsonArray)row["areas"]!)[0]!["specifiedAllowance"]!).Add(new JsonObject { ["elementTypeKey"] = own });

        IDictionary<string, object> upgraded = FooterGridLayout.BuildConfiguration(config);
        JsonObject upgradedRow = ((JsonArray)upgraded["blocks"]).OfType<JsonObject>().First(b => (string?)b["contentElementTypeKey"] == FooterBuilderAliases.RowKey.ToString());
        JsonArray first = (JsonArray)((JsonArray)upgradedRow["areas"]!)[0]!["specifiedAllowance"]!;
        Assert.Contains(first, a => (string?)a!["elementTypeKey"] == own);
        Assert.Equal(FooterGridLayout.ItemKeys.Count + 1, first.Count);
        Assert.True(FooterGridLayout.IsEquivalent(upgraded, FooterGridLayout.BuildConfiguration(upgraded)));
    }

    [Fact]
    public void PageGrid_IsUnchangedByTheSharedBuilder()
    {
        IDictionary<string, object> config = BlockGridLayout.BuildConfiguration(null);
        Assert.Equal("Add section or block", config["createLabel"]);
        Assert.DoesNotContain(((JsonArray)config["blocks"]).OfType<JsonObject>(),
            b => (string?)b["contentElementTypeKey"] == FooterBuilderAliases.RowKey.ToString());
        JsonObject section = ((JsonArray)config["blocks"]).OfType<JsonObject>().First(b => (string?)b["contentElementTypeKey"] == SiteBuilderAliases.SectionBlockKey.ToString());
        Assert.Empty((JsonArray)((JsonArray)section["areas"]!)[0]!["specifiedAllowance"]!);
    }

    // ------------------------------------------------------------------ choices and layout

    [Theory]
    [InlineData("equal", 3, "minmax(0, 1fr) minmax(0, 1fr) minmax(0, 1fr)")]
    [InlineData("wide-first", 4, "minmax(0, 2fr) minmax(0, 1fr) minmax(0, 1fr) minmax(0, 1fr)")]
    [InlineData("wide-last", 2, "minmax(0, 1fr) minmax(0, 2fr)")]
    [InlineData("wide-middle", 3, "minmax(0, 1fr) minmax(0, 2fr) minmax(0, 1fr)")]
    [InlineData("wide-middle", 2, "minmax(0, 1fr) minmax(0, 1fr)")]
    [InlineData("wide-first", 1, "minmax(0, 1fr)")]
    public void Columns_ShareTheWidthAsChosen(string widths, int count, string expected) =>
        Assert.Equal(expected, FooterBuilderBlockMapper.GridTemplate(widths, count));

    [Fact]
    public void UnknownChoices_ReadAsTheFirstChoice()
    {
        Assert.Equal("wide-last", FooterBuilderChoices.Pick(FooterBuilderChoices.ColumnWidths, " Wide-Last "));
        Assert.Equal("equal", FooterBuilderChoices.Pick(FooterBuilderChoices.ColumnWidths, "zig-zag"));
        Assert.Equal("stack", FooterBuilderChoices.Pick(FooterBuilderChoices.PhoneLayouts, null));
    }

    // ------------------------------------------------------------------ markup

    [Fact]
    public void Row_RendersOnlyFilledColumns_WithItsGridAndLook()
    {
        FooterRowRenderModel row = new("umbfy-footer-row umbfy-has-bg", "background-color:var(--umbfy-color-primary);", "contact",
            FooterBuilderBlockMapper.GridTemplate("wide-first", 2), ["<p>a</p>", "<p>b</p>"]);
        string html = FooterBuilderMarkup.RenderRow(row);
        Assert.StartsWith("<div class=\"umbfy-footer-row umbfy-has-bg\" id=\"contact\" style=\"background-color:var(--umbfy-color-primary); --umbfy-footer-row-cols: minmax(0, 2fr) minmax(0, 1fr)\"", html, StringComparison.Ordinal);
        Assert.Contains("data-columns=\"2\"><div class=\"umbfy-footer-row__col\"><p>a</p></div><div class=\"umbfy-footer-row__col\"><p>b</p></div>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Brand_ShowsBothLogos_SoEachRowCanPickTheRightOne()
    {
        string html = FooterBuilderMarkup.RenderBrand(new FooterBrandRenderModel(Frame("brand"), Footer().Brand, true, "Design studio"));
        Assert.Contains("umbfy-footer-brand--pair", html, StringComparison.Ordinal);
        Assert.Contains("class=\"umbfy-brand__logo umbfy-footer-brand__main\" src=\"/media/logo.svg\"", html, StringComparison.Ordinal);
        Assert.Contains("class=\"umbfy-brand__logo umbfy-brand__logo--alt umbfy-footer-brand__inverse\" src=\"/media/logo-inverse.svg\"", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split("loading=\"lazy\"").Length - 1);
        Assert.Contains("<p class=\"umbfy-footer-brand__tagline\">Design studio</p>", html, StringComparison.Ordinal);

        string text = FooterBuilderMarkup.RenderBrand(new FooterBrandRenderModel(Frame("brand"), Footer().Brand, false, null));
        Assert.Contains("<span class=\"umbfy-brand__text\">Acme</span>", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Links_AreANamedNavigation_ListOrInline()
    {
        UmbfyLink[] links = [Link("About", "/about/"), Link("Blog", "https://blog.acme.test/")];
        string list = FooterBuilderMarkup.RenderLinks(new FooterLinksRenderModel(Frame("links"), "Company", "Company", links, false));
        Assert.StartsWith("<nav class=\"umbfy-footer-item umbfy-footer-links umbfy-footer-item--start\" aria-label=\"Company\">", list, StringComparison.Ordinal);
        Assert.Contains("<h2 class=\"umbfy-footer__group-title\">Company</h2><ul><li><a href=\"/about/\">About</a></li>", list, StringComparison.Ordinal);

        string inline = FooterBuilderMarkup.RenderLinks(new FooterLinksRenderModel(Frame("links"), null, "Main menu", links, true));
        Assert.Contains("umbfy-footer-links--inline\" aria-label=\"Main menu\"><ul>", inline, StringComparison.Ordinal);
        Assert.DoesNotContain("<h2", inline, StringComparison.Ordinal);
    }

    [Fact]
    public void Contact_IsAnAddress_CompactOrLarge()
    {
        FooterContactRenderModel compact = new(Frame("contact"), "Visit us", false, "hello@acme.test", "+44 20 7946 0000", ["1 High Street", "London"], ["Mon–Fri 9–5"]);
        string html = FooterBuilderMarkup.RenderContact(compact);
        Assert.Contains("<address><p>1 High Street<br />London</p><p><a href=\"tel:+442079460000\">+44 20 7946 0000</a></p><p><a href=\"mailto:hello@acme.test\">hello@acme.test</a></p></address>", html, StringComparison.Ordinal);
        Assert.Contains("<p class=\"umbfy-footer__hours\">Mon–Fri 9–5</p>", html, StringComparison.Ordinal);

        string large = FooterBuilderMarkup.RenderContact(compact with { Large = true, Address = [], OpeningHours = [] });
        Assert.Contains("<a class=\"umbfy-footer__reach-link umbfy-footer__reach-email\" href=\"mailto:hello@acme.test\">", large, StringComparison.Ordinal);
        Assert.Contains("umbfy-footer-contact--large", large, StringComparison.Ordinal);

        // Never a mailto: for something that is not an email address.
        Assert.DoesNotContain("mailto", FooterBuilderMarkup.RenderContact(compact with { Email = "not an email" }), StringComparison.Ordinal);
    }

    [Fact]
    public void Text_Statement_UsesTheDisplayHeading()
    {
        string statement = FooterBuilderMarkup.RenderText(new FooterTextRenderModel(Frame("text"), "Have a project in mind?", "<p>Talk to us.</p>", Statement: true));
        Assert.Contains("<h2 class=\"umbfy-footer__statement-heading\">Have a project in mind?</h2>", statement, StringComparison.Ordinal);
        Assert.Contains("umbfy-footer__statement-text", statement, StringComparison.Ordinal);

        string standard = FooterBuilderMarkup.RenderText(new FooterTextRenderModel(Frame("text"), "About", "<p>We build websites.</p>"));
        Assert.Contains("<h2 class=\"umbfy-footer__group-title\">About</h2><div class=\"umbfy-footer-text__body\"><p>We build websites.</p></div>", standard, StringComparison.Ordinal);
    }

    [Fact]
    public void Legal_ShowsCopyrightAndLinks()
    {
        string html = FooterBuilderMarkup.RenderLegal(new FooterLegalRenderModel(Frame("legal"), "© 2026 Acme", [Link("Privacy", "/privacy/")]));
        Assert.Contains("<p class=\"umbfy-footer__copyright\">&#169; 2026 Acme</p><nav class=\"umbfy-footer__legal\" aria-label=\"Legal\"><ul><li><a href=\"/privacy/\">Privacy</a></li></ul></nav>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void CustomFooter_IsTheSiteFooterLandmark_WithItsFooterDesign()
    {
        string html = FooterBuilderMarkup.RenderFooter(Footer(new FooterDesign { Background = "light", Logo = "original" }), "<div>rows</div>");
        Assert.Equal(
            "<footer class=\"umbfy-component umbfy-component--footer umbfy-footer--custom umbfy-footer--bg-light umbfy-footer--logo-original\" data-umbfy-component=\"footer\" data-umbfy-theme=\"theme\"><div>rows</div></footer>",
            html);
    }

    [Fact]
    public void Markup_EncodesEditorText()
    {
        string html = FooterBuilderMarkup.RenderLinks(new FooterLinksRenderModel(Frame("links"), "<script>", "<script>", [Link("<b>", "/x/")], false));
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", html, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ Start from this style

    private static JsonObject ButtonList() => (JsonObject)JsonNode.Parse("""
        {"layout":{"Umbraco.BlockList":[{"contentKey":"11111111-1111-4111-8111-111111111111"}]},
         "contentData":[{"contentTypeKey":"a1000001-0005-4000-8000-000000000001","key":"11111111-1111-4111-8111-111111111111","values":[]}],
         "settingsData":[],
         "expose":[{"contentKey":"11111111-1111-4111-8111-111111111111","culture":null,"segment":null}]}
        """)!;

    private static FooterSeedSource Source(string variant, bool cta = true, bool newsletter = false) => new(
        variant,
        cta ? "Ready to start?" : null,
        cta ? "We reply within a day & a half." : null,
        cta ? ButtonList() : null,
        [
            new FooterSeedColumn("Company", JsonNode.Parse("""[{"name":"About","url":"/about/"}]""")),
            new FooterSeedColumn("Empty", new JsonArray()),
            new FooterSeedColumn("Help", JsonNode.Parse("""[{"name":"Docs","url":"/docs/"}]""")),
        ],
        ShowContact: true,
        ShowSocial: true,
        newsletter ? (JsonObject)JsonNode.Parse("""{"contentTypeKey":"a1000001-0008-4000-8000-000000000022","key":"22222222-2222-4222-8222-222222222222","values":[{"alias":"heading","value":"News"}]}""")! : null);

    private static IEnumerable<JsonObject> Rows(JsonObject value) => ((JsonArray)value["layout"]!["Umbraco.BlockGrid"]!).OfType<JsonObject>();

    private static IEnumerable<string> ContentTypes(JsonObject value) =>
        ((JsonArray)value["contentData"]!).OfType<JsonObject>().Select(c => (string)c["contentTypeKey"]!);

    [Fact]
    public void Seed_Corporate_GivesCtaBand_MainRow_AndBottomBar()
    {
        FooterSeedResult seeded = FooterLayoutSeeder.Seed(Source("corporate"));
        Assert.Equal(new[] { "Call to action (light band)", "Main: logo and social links, 2 link column(s), contact details", "Bottom bar: copyright and legal links" }, seeded.Rows);
        JsonObject[] rows = Rows(seeded.Value).ToArray();
        Assert.Equal(3, rows.Length);
        Assert.All(rows, r => Assert.NotNull(r["settingsKey"]));

        // Main row: logo + social, two link columns (the empty one is skipped), then contact.
        JsonArray mainAreas = (JsonArray)rows[1]["areas"]!;
        Assert.Equal(4, mainAreas.Count);
        Assert.Equal(2, ((JsonArray)mainAreas[0]!["items"]!).Count);

        string[] types = ContentTypes(seeded.Value).ToArray();
        Assert.Equal(2, types.Count(t => t == FooterBuilderAliases.LinksKey.ToString()));
        Assert.Contains(FooterBuilderAliases.ContactKey.ToString(), types);
        Assert.Contains(FooterBuilderAliases.ButtonsKey.ToString(), types);
    }

    [Fact]
    public void Seed_Agency_LeadsWithAStatementAndLargeContact()
    {
        FooterSeedResult seeded = FooterLayoutSeeder.Seed(Source("agency"));
        Assert.StartsWith("Statement", seeded.Rows[0], StringComparison.Ordinal);
        string json = seeded.Value.ToJsonString();
        Assert.Contains("\"value\":\"[\\u0022statement\\u0022]\"", json, StringComparison.Ordinal);
        Assert.Contains("\"value\":\"[\\u0022large\\u0022]\"", json, StringComparison.Ordinal);
        // Contact sits in the statement row, not again in the main row.
        Assert.Single(ContentTypes(seeded.Value), t => t == FooterBuilderAliases.ContactKey.ToString());
        // Editor text is encoded into the rich text markup.
        JsonObject text = ((JsonArray)seeded.Value["contentData"]!).OfType<JsonObject>().First(c => (string?)c["contentTypeKey"] == FooterBuilderAliases.TextKey.ToString());
        string markup = (string)((JsonArray)text["values"]!).OfType<JsonObject>().First(v => (string?)v["alias"] == "text")["value"]!["markup"]!;
        Assert.Equal("<p>We reply within a day &amp; a half.</p>", markup);
    }

    [Fact]
    public void Seed_Minimal_IsOneQuietRow()
    {
        FooterSeedResult seeded = FooterLayoutSeeder.Seed(Source("minimal"));
        Assert.Single(Rows(seeded.Value));
        Assert.DoesNotContain(FooterBuilderAliases.LinksKey.ToString(), ContentTypes(seeded.Value));
    }

    [Fact]
    public void Seed_Campaign_UsesTheBrandColour_AndProductKeepsTheNewsletter()
    {
        Assert.Contains("color.primary", FooterLayoutSeeder.Seed(Source("campaign")).Value.ToJsonString(), StringComparison.Ordinal);

        FooterSeedResult product = FooterLayoutSeeder.Seed(Source("product", newsletter: true));
        Assert.Contains("Newsletter signup", product.Rows);
        Assert.Contains(SiteBuilderAliases.NewsletterBlockKey.ToString(), ContentTypes(product.Value));
        // The copy gets a new key: the original block stays where it was.
        Assert.DoesNotContain("22222222-2222-4222-8222-222222222222", product.Value.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Seed_GivesEveryBlockANewUniqueKey_AndExposesEveryContent()
    {
        JsonObject value = FooterLayoutSeeder.Seed(Source("corporate", newsletter: true)).Value;
        string[] keys = ((JsonArray)value["contentData"]!).Concat((JsonArray)value["settingsData"]!)
            .OfType<JsonObject>().Select(c => (string)c["key"]!).ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.DoesNotContain("11111111-1111-4111-8111-111111111111", value.ToJsonString(), StringComparison.Ordinal);
        Assert.Equal(((JsonArray)value["contentData"]!).Count, ((JsonArray)value["expose"]!).Count);

        // Every layout key points at a content or settings element that exists.
        HashSet<string> known = keys.ToHashSet();
        foreach (Match match in Regex.Matches(((JsonObject)value["layout"]!).ToJsonString(), "\"(content|settings)Key\":\"([0-9a-f-]{36})\"").Cast<Match>())
        {
            Assert.Contains(match.Groups[2].Value, known);
        }
    }

    [Fact]
    public void Seed_OnlyStoresKnownChoiceValues()
    {
        string json = FooterLayoutSeeder.Seed(Source("centered")).Value.ToJsonString();
        string[] all =
        [
            .. FooterBuilderChoices.ColumnWidths, .. FooterBuilderChoices.PhoneLayouts, .. FooterBuilderChoices.ContactStyles,
            .. FooterBuilderChoices.SocialStyles, .. FooterBuilderChoices.Alignments, .. FooterBuilderChoices.TextStyles,
            .. FooterBuilderChoices.VerticalAlignments,
        ];
        foreach (Match match in Regex.Matches(json, "\"value\":\"\\[\\\\u0022([a-z-]+)\\\\u0022\\]\"").Cast<Match>())
        {
            Assert.Contains(match.Groups[1].Value, all);
        }

        Assert.Contains("\"value\":\"[\\u0022center\\u0022]\"", json, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ kits

    [Fact]
    public void AgencyKit_ShipsACustomFooter_BuiltFromFooterBlocks()
    {
        string path = Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/StarterSites/Kits/agency.json");
        JsonNode kit = JsonNode.Parse(File.ReadAllText(path))!;
        JsonArray layout = (JsonArray)kit["home"]!["values"]![FooterBuilderAliases.FooterLayout]!;
        Assert.Equal(3, layout.Count);

        HashSet<string> types = [];
        void Walk(JsonNode? node)
        {
            if (node is JsonObject obj)
            {
                if ((string?)obj["type"] is { } type)
                {
                    types.Add(BlueprintValueConverter.BlockTypes.TryGetValue(type, out string? alias) ? alias : type);
                }

                foreach ((_, JsonNode? child) in obj)
                {
                    Walk(child);
                }
            }
            else if (node is JsonArray array)
            {
                foreach (JsonNode? child in array)
                {
                    Walk(child);
                }
            }
        }

        Walk(layout);
        string[] footerTypes = [FooterBuilderAliases.Row, .. FooterBuilderAliases.Items, SiteBuilderAliases.NewsletterBlock, "umbfyButton"];
        Assert.All(types, t => Assert.Contains(t, footerTypes));
        Assert.Contains(FooterBuilderAliases.Text, types);
        Assert.Contains(FooterBuilderAliases.Legal, types);
    }

    private static string Root()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir!;
    }
}
