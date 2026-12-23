using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.7 Header Builder: the Header Layout grid, row/item markup, the phone menu and "Start from this style".</summary>
public sealed class HeaderBuilderTests
{
    private static readonly UmbfyLinkResolver Links = new();
    private static readonly NavigationResolver Resolver = new(Links);

    private static ResolvedNavigation Menu(int count) => Resolver.Resolve(
        Enumerable.Range(1, count).Select(i => new NavigationItem("Item " + i, new UmbfyLinkInput(null, Url: "/p" + i + "/"), SortOrder: i)).ToArray(),
        "/",
        "horizontal",
        maxDepth: 2);

    private static HeaderRenderModel Header(HeaderDesign? design = null, bool transparent = false) => new(
        BrandIdentity.CreateDemo(),
        Menu(3),
        null,
        HeaderConfiguration.CreateDefault() with { Transparent = transparent },
        "standard",
        StarterKitConstants.DefaultThemeId,
        "umbfy-component umbfy-component--header",
        Design: design);

    private static HeaderBuildState State(HeaderRenderModel? header = null) =>
        new(header ?? Header(), _ => new HeaderMenu(Menu(3), null, null), UmbfyContactDetails.Empty, []);

    // ------------------------------------------------------------------ schema

    [Fact]
    public void HeaderLayout_IsAHeaderProperty_AndTheSchemaVersionMoved()
    {
        Assert.Contains(HeaderBuilderAliases.HeaderLayout, SiteBuilderAliases.HeaderProperties);
        Assert.Contains(HeaderBuilderAliases.HeaderLayout, SiteBuilderAliases.SiteConfigurationProperties);
        Assert.Equal("starter-kit-site-builder-v60", SiteBuilderAliases.SchemaVersion);
    }

    [Fact]
    public void HeaderBuilderKeys_AreUnique_AndNeverCollideWithOtherPackageKeys()
    {
        Guid[] keys = GuidFields(typeof(HeaderBuilderAliases));
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.All(keys, k => Assert.StartsWith("a1000001-6667-", k.ToString(), StringComparison.Ordinal));
        Assert.Empty(keys.Intersect(GuidFields(typeof(SiteBuilderAliases))));
        Assert.Empty(keys.Intersect(GuidFields(typeof(FooterBuilderAliases))));
    }

    [Fact]
    public void HeaderGrid_HasRowsAtTheRoot_WithThreeZones_AndOnlyHeaderItemsInThem()
    {
        IDictionary<string, object> config = HeaderGridLayout.BuildConfiguration(null);
        JsonObject[] blocks = ((JsonArray)config["blocks"]).OfType<JsonObject>().ToArray();

        JsonObject row = Assert.Single(blocks, b => (string?)b["contentElementTypeKey"] == HeaderBuilderAliases.RowKey.ToString());
        Assert.True((bool)row["allowAtRoot"]!);
        Assert.False((bool)row["allowInAreas"]!);
        JsonObject[] areas = ((JsonArray)row["areas"]!).OfType<JsonObject>().ToArray();
        Assert.Equal(HeaderBuilderAliases.Zones, areas.Select(a => (string)a["alias"]!).ToArray());
        foreach (JsonObject area in areas)
        {
            string[] allowed = ((JsonArray)area["specifiedAllowance"]!).Select(a => (string)a!["elementTypeKey"]!).ToArray();
            Assert.Equal(HeaderGridLayout.ItemKeys.Select(k => k.ToString()), allowed);
        }

        Assert.Equal(HeaderBuilderAliases.Items.Count, blocks.Length - 1);
        foreach (JsonObject item in blocks.Where(b => b != row))
        {
            Assert.False((bool)item["allowAtRoot"]!);
            Assert.True((bool)item["allowInAreas"]!);
        }

        Assert.True(HeaderGridLayout.IsEquivalent(config, HeaderGridLayout.BuildConfiguration(config)));
    }

    [Fact]
    public void HeaderGrid_KeepsBlocksAnAgencyAddedItself()
    {
        JsonObject custom = new() { ["contentElementTypeKey"] = Guid.NewGuid().ToString(), ["label"] = "Language switcher" };
        IDictionary<string, object> config = HeaderGridLayout.BuildConfiguration(new Dictionary<string, object> { ["blocks"] = new JsonArray(custom) });
        Assert.Contains(((JsonArray)config["blocks"]).OfType<JsonObject>(), b => (string?)b["label"] == "Language switcher");
    }

    [Fact]
    public void UnknownChoices_ReadAsTheFirstChoice()
    {
        Assert.Equal("standard", HeaderBuilderChoices.Pick(HeaderBuilderChoices.Shapes, "hovering"));
        Assert.Equal("floating", HeaderBuilderChoices.Pick(HeaderBuilderChoices.Shapes, " Floating "));
        Assert.Equal("none", HeaderBuilderChoices.Pick(HeaderBuilderChoices.Edges, null));
    }

    // ------------------------------------------------------------------ markup

    [Fact]
    public void Row_RendersItsZones_AndLeavesAnEmptyCentreOut()
    {
        string html = HeaderBuilderMarkup.RenderRow(new HeaderRowRenderModel(
            "umbfy-header-row umbfy-header-row--standard umbfy-header-row--no-center", null, "umbfy-header-row__inner umbfy-container", null, "top", "<i>a</i>", "", "<i>b</i>"));
        Assert.Contains("id=\"top\"", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-header-zone--start\"><i>a</i>", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-header-zone--end\"><i>b</i>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-header-zone--center", html, StringComparison.Ordinal);
    }

    [Fact]
    public void PrimaryMenu_OwnsTheMenuButton_LaterMenusDoNot()
    {
        HeaderBuildState state = State();
        Assert.True(state.ClaimPrimary());
        Assert.False(state.ClaimPrimary());
        Assert.True(state.HasPrimaryMenu);

        string primary = HeaderBuilderMarkup.RenderMenu(new HeaderMenuRenderModel(new HeaderItemFrame("umbfy-header-item umbfy-header-menu"), "<nav></nav>", true));
        Assert.Contains("data-umbfy-nav-toggle", primary, StringComparison.Ordinal);
        Assert.Contains("aria-controls=\"umbfy-mobile-nav\"", primary, StringComparison.Ordinal);
        string secondary = HeaderBuilderMarkup.RenderMenu(new HeaderMenuRenderModel(new HeaderItemFrame("umbfy-header-item umbfy-header-menu"), "<nav></nav>", false));
        Assert.DoesNotContain("data-umbfy-nav-toggle", secondary, StringComparison.Ordinal);
    }

    [Fact]
    public void CustomHeader_IsTheHeaderLandmark_WithThePhoneMenuOnlyWhenThereIsAMenu()
    {
        HeaderBuildState none = State();
        string plain = HeaderBuilderMarkup.RenderHeader(Header(), "<div class=\"umbfy-header-row umbfy-header-row--standard\"></div>", none);
        Assert.StartsWith("<header class=\"umbfy-component umbfy-component--header umbfy-header--custom umbfy-header--sticky\"", plain, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-variant=\"custom\"", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("data-umbfy-mobile-nav", plain, StringComparison.Ordinal);

        // A top bar's links come before the main bar in block order; the main navigation still leads the phone menu.
        HeaderBuildState state = State();
        state.AddToDrawer("<div class=\"umbfy-mobile-nav__section\">top links</div>");
        state.ClaimPrimary();
        state.AddToDrawer("<nav id=\"umbfy-mobile-nav-list\">menu</nav>", first: true);
        state.AddToDrawer("<div class=\"umbfy-mobile-nav__section\">buttons</div>");
        string html = HeaderBuilderMarkup.RenderHeader(Header(), "<div class=\"umbfy-header-row umbfy-header-row--floating\"></div>", state);
        Assert.Contains("umbfy-header--has-drawer", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-header--has-floating", html, StringComparison.Ordinal);
        Assert.Contains("id=\"umbfy-mobile-nav\" class=\"umbfy-mobile-nav\" hidden data-umbfy-mobile-nav", html, StringComparison.Ordinal);
        Assert.Contains("role=\"dialog\" aria-modal=\"true\"", html, StringComparison.Ordinal);
        int menu = html.IndexOf("menu</nav>", StringComparison.Ordinal);
        Assert.True(menu < html.IndexOf("top links</div>", StringComparison.Ordinal));
        Assert.True(html.IndexOf("top links</div>", StringComparison.Ordinal) < html.IndexOf("buttons</div>", StringComparison.Ordinal));
        Assert.Contains("data-umbfy-nav-close", html, StringComparison.Ordinal);
    }

    [Fact]
    public void CustomHeader_KeepsHeaderDesign_TransparentAndTheDropdownPhoneMenu()
    {
        HeaderBuildState state = State();
        state.ClaimPrimary();
        HeaderDesign look = new() { Shadow = "soft", HideOnScroll = true, MobileLayout = "dropdown", Height = "tall", MenuGap = "loose" };
        HeaderDesign design = look with { LogoPosition = "center", MenuAlign = "start", CtaPosition = "menu" };
        string html = HeaderBuilderMarkup.RenderHeader(Header(design, transparent: true), string.Empty, state);
        string classes = Regex.Match(html, "<header class=\"([^\"]+)\"").Groups[1].Value;
        Assert.Contains("umbfy-header--transparent", classes, StringComparison.Ordinal);
        foreach (string css in look.CssClasses())
        {
            Assert.Contains(css, classes, StringComparison.Ordinal);
        }

        // Layout options belong to the Header Styles: the rows place the logo, menu and buttons.
        Assert.DoesNotContain("umbfy-header--logo-", classes, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-header--menu-", classes, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-header--cta-", classes, StringComparison.Ordinal);

        Assert.Contains("role=\"region\" aria-label=\"Mobile navigation\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Items_AreNamedAndEncoded()
    {
        HeaderItemFrame frame = new("umbfy-header-item umbfy-header-links");
        string links = HeaderBuilderMarkup.RenderLinks(new HeaderLinksRenderModel(frame, "Support & help", [Links.Resolve(new UmbfyLinkInput("Docs", Url: "https://docs.test/"))]));
        Assert.StartsWith("<nav class=\"umbfy-header-item umbfy-header-links\" aria-label=\"Support &amp; help\"><ul><li><a href=\"https://docs.test/\"", links, StringComparison.Ordinal);

        string contact = HeaderBuilderMarkup.RenderContact(new HeaderContactRenderModel(frame, "+44 (20) 7946 0000", "not an email"));
        Assert.Contains("href=\"tel:+442079460000\"", contact, StringComparison.Ordinal);
        Assert.DoesNotContain("mailto:", contact, StringComparison.Ordinal);

        string text = HeaderBuilderMarkup.RenderText(new HeaderTextRenderModel(frame, "<b>New</b>", null, "badge"));
        Assert.Contains("umbfy-header-text--badge", text, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;New&lt;/b&gt;", text, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ start from this style

    private static readonly JsonNode Buttons = JsonNode.Parse("""
        {"layout":{"Umbraco.BlockList":[{"contentKey":"11111111-1111-4111-8111-111111111111"}]},
         "contentData":[{"contentTypeKey":"a1000001-0000-4000-8000-000000000001","key":"11111111-1111-4111-8111-111111111111","values":[]}],
         "settingsData":[],"expose":[{"contentKey":"11111111-1111-4111-8111-111111111111"}]}
        """)!;

    private static string[] Zone(JsonObject value, int row, Guid area)
    {
        Dictionary<string, string> types = ((JsonArray)value["contentData"]!).OfType<JsonObject>()
            .ToDictionary(c => (string)c["key"]!, c => (string)c["contentTypeKey"]!);
        JsonObject layout = (JsonObject)((JsonArray)value["layout"]!["Umbraco.BlockGrid"]!)[row]!;
        JsonObject? zone = ((JsonArray)layout["areas"]!).OfType<JsonObject>().FirstOrDefault(a => (string?)a["key"] == area.ToString());
        Guid[] items = [HeaderBuilderAliases.LogoKey, HeaderBuilderAliases.MenuKey, HeaderBuilderAliases.ButtonsKey, HeaderBuilderAliases.LinksKey, HeaderBuilderAliases.ContactKey];
        string[] names = ["logo", "menu", "buttons", "links", "contact"];
        return zone is null
            ? []
            : ((JsonArray)zone["items"]!).Select(i => names[Array.IndexOf(items, Guid.Parse(types[(string)i!["contentKey"]!]))]).ToArray();
    }

    [Theory]
    [InlineData("standard", "logo", "", "menu,buttons")]
    [InlineData("centered", "logo", "menu", "buttons")]
    [InlineData("split", "menu", "logo", "buttons")]
    [InlineData("landing", "logo", "", "buttons")]
    public void Seed_LaysTheMainBarOutLikeTheStyle(string variant, string start, string center, string end)
    {
        JsonObject value = HeaderLayoutSeeder.Seed(new HeaderSeedSource(variant, false, null, Buttons)).Value;
        Assert.Single((JsonArray)value["layout"]!["Umbraco.BlockGrid"]!);
        Assert.Equal(start, string.Join(',', Zone(value, 0, HeaderBuilderAliases.ZoneStartAreaKey)));
        Assert.Equal(center, string.Join(',', Zone(value, 0, HeaderBuilderAliases.ZoneCenterAreaKey)));
        Assert.Equal(end, string.Join(',', Zone(value, 0, HeaderBuilderAliases.ZoneEndAreaKey)));
    }

    [Fact]
    public void Seed_TurnsTheUtilityBarIntoACompactTopRow_AndFloatingIntoAFloatingBar()
    {
        HeaderSeedResult result = HeaderLayoutSeeder.Seed(new HeaderSeedSource("floating", true, "umb://document/0a1b2c3d4e5f40718293a4b5c6d7e8f9", null));
        JsonObject value = result.Value;
        Assert.Equal(2, ((JsonArray)value["layout"]!["Umbraco.BlockGrid"]!).Count);
        Assert.Equal(["contact"], Zone(value, 0, HeaderBuilderAliases.ZoneStartAreaKey));
        Assert.Equal(["links"], Zone(value, 0, HeaderBuilderAliases.ZoneEndAreaKey));
        Assert.Equal(["menu"], Zone(value, 1, HeaderBuilderAliases.ZoneEndAreaKey));
        string json = value.ToJsonString();
        Assert.Contains("umb://document/0a1b2c3d4e5f40718293a4b5c6d7e8f9", json, StringComparison.Ordinal);
        Assert.Contains("\"value\":\"[\\u0022compact\\u0022]\"", json, StringComparison.Ordinal);
        Assert.Contains("\"value\":\"[\\u0022floating\\u0022]\"", json, StringComparison.Ordinal);
        Assert.Equal(2, result.Rows.Count);
        Assert.StartsWith("Floating main bar", result.Rows[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Seed_GivesEveryBlockANewUniqueKey_AndOnlyKnownChoices()
    {
        JsonObject value = HeaderLayoutSeeder.Seed(new HeaderSeedSource("minimal", true, null, Buttons)).Value;
        string[] keys = ((JsonArray)value["contentData"]!).Concat((JsonArray)value["settingsData"]!)
            .OfType<JsonObject>().Select(c => (string)c["key"]!).ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());
        string json = value.ToJsonString();
        Assert.DoesNotContain("11111111-1111-4111-8111-111111111111", json, StringComparison.Ordinal);
        Assert.Equal(((JsonArray)value["contentData"]!).Count, ((JsonArray)value["expose"]!).Count);

        HashSet<string> known = keys.ToHashSet();
        foreach (Match match in Regex.Matches(((JsonObject)value["layout"]!).ToJsonString(), "\"(content|settings)Key\":\"([0-9a-f-]{36})\"").Cast<Match>())
        {
            Assert.Contains(match.Groups[2].Value, known);
        }

        string[] all = [.. HeaderBuilderChoices.Shapes, .. HeaderBuilderChoices.Heights, .. HeaderBuilderChoices.Edges];
        foreach (Match match in Regex.Matches(json, "\"value\":\"\\[\\\\u0022([a-z-]+)\\\\u0022\\]\"").Cast<Match>())
        {
            Assert.Contains(match.Groups[1].Value, all);
        }
    }

    // ------------------------------------------------------------------ kits

    [Fact]
    public void SaasKit_ShipsACustomHeader_WithATopBarAndAFloatingMainBar()
    {
        string path = Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/StarterSites/Kits/saas.json");
        JsonNode kit = JsonNode.Parse(File.ReadAllText(path))!;
        JsonArray layout = (JsonArray)kit["home"]!["values"]![HeaderBuilderAliases.HeaderLayout]!;
        Assert.Equal(2, layout.Count);
        Assert.Equal("floating", (string?)layout[1]!["settings"]!["shape"]);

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
        string[] headerTypes = [HeaderBuilderAliases.Row, .. HeaderBuilderAliases.Items, "umbfyButton"];
        Assert.All(types, t => Assert.Contains(t, headerTypes));
        Assert.Contains(HeaderBuilderAliases.Menu, types);
        Assert.Contains(HeaderBuilderAliases.Logo, types);
    }

    private static Guid[] GuidFields(Type type) => type.GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.FieldType == typeof(Guid)).Select(f => (Guid)f.GetValue(null)!).ToArray();

    [Fact]
    public void SaasKit_SeedsSearch_AHeaderSearchButton_AHiddenResultsPage_AndTheSiteSetting()
    {
        string path = Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/StarterSites/Kits/saas.json");
        JsonNode kit = JsonNode.Parse(File.ReadAllText(path))!;
        JsonObject home = (JsonObject)kit["home"]!;
        Assert.Equal("$page:search", (string?)home["values"]!["searchResultsPage"]);

        // The header search box is only drawn when its results page resolves, so it must name the seeded page.
        JsonNode search = home["values"]![HeaderBuilderAliases.HeaderLayout]!.AsArray()
            .SelectMany(row => row!["areas"]!.AsObject().SelectMany(area => area.Value!.AsArray()))
            .Single(item => (string?)item!["type"] == "headerSearch")!;
        Assert.Equal("$page:search", (string?)search["resultsPage"]);
        Assert.Contains((string?)search["style"], HeaderBuilderChoices.SearchStyles);

        JsonObject page = home["children"]!.AsArray().Select(c => c!.AsObject())
            .Single(c => (string?)c["ref"] == "search");
        Assert.True((bool?)page["values"]!["umbracoNaviHide"]);
        Assert.True((bool?)page["values"]![SiteBuilderAliases.NoIndex]);
        Assert.Equal("searchResults", (string?)page["blocks"]![0]!["type"]);
    }

    [Fact]
    public void HeaderPopovers_UseThePagesColours_NotTheDarkRowsFlippedText()
    {
        // In a dark header row the text tokens flip to near-white; a pop-over that paints the light page surface
        // and reads those tokens showed white text on white (measured 1.05:1 in the SaaS kit's top bar).
        string css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        Assert.Matches(@"\.umbfy-site \{\s*--umbfy-popover-fg: var\(--umbfy-color-text-primary", css);

        foreach (string selector in new[]
                 {
                     ".umbfy-header-search__input {",
                     ".umbfy-header-search--button > .umbfy-header-search__form {",
                     ".umbfy-header-languages--menu > .umbfy-header-languages__list {",
                 })
        {
            int start = css.IndexOf(selector, StringComparison.Ordinal);
            Assert.True(start >= 0, selector);
            string rule = css[start..css.IndexOf('}', start)];
            Assert.Contains("color: var(--umbfy-popover-fg", rule, StringComparison.Ordinal);
            Assert.Contains("background: var(--umbfy-popover-bg", rule, StringComparison.Ordinal);
        }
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
