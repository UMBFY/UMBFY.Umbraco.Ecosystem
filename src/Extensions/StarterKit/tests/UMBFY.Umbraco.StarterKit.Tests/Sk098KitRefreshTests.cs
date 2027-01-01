using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.98: the kits use the 0.91–0.97 blocks (Map, Safe Embed, Code Block, Team, Process, Case Studies, Countdown,
/// Schedule) and the phone dock, and a plain-text heading gets {{siteName}} replaced like every other text.
/// </summary>
public sealed class Sk098KitRefreshTests
{
    private static readonly EmbeddedStarterSiteCatalog Catalog = new();
    private static readonly Guid CtaKey = Guid.NewGuid();

    private static IEnumerable<JsonObject> Blocks(string kit, string? page = null) =>
        Catalog.Find(kit)!.Home.SelfAndDescendants()
            .Where(p => page is null || p.Ref == page)
            .SelectMany(p => p.Blocks.OfType<JsonObject>());

    private static IEnumerable<string> Types(string kit, string? page = null) => Blocks(kit, page).Select(b => (string)b["type"]!);

    private static string? Variant(JsonObject block) => (string?)block["settings"]?["variant"];

    [Theory]
    [InlineData("map", "umbfyMap")]
    [InlineData("embed", "umbfyEmbed")]
    [InlineData("code", "umbfyCodeBlock")]
    [InlineData("instagram", "umbfyInstagramFeed")]
    [InlineData("instagramFeed", "umbfyInstagramFeed")]
    [InlineData("siteMap", "umbfySiteMap")]
    [InlineData("sitemap", "umbfySiteMap")]
    [InlineData("heroSlider", "umbfyHeroSlider")]
    public void ShortBlockNames_ResolveToTheElementTypes(string name, string alias) =>
        Assert.Equal(alias, BlueprintValueConverter.BlockTypes[name]);

    /// <summary>
    /// The footer's call to action is on every page. A page's own CTA band with the same heading shows the same
    /// question twice in a row at the bottom of that page, as the Agency home page did before 0.106.0 (#265).
    /// </summary>
    [Fact]
    public void NoKitPage_RepeatsTheFootersCallToAction()
    {
        foreach (StarterSiteBlueprint kit in Catalog.All)
        {
            HashSet<string> footer = new(StringComparer.OrdinalIgnoreCase);
            if ((string?)kit.Home.Values["footerCtaHeading"] is { Length: > 0 } heading)
            {
                footer.Add(heading.Trim());
            }

            foreach (JsonObject text in Descendants(kit.Home.Values["footerLayout"]).Where(o => (string?)o["type"] == "footerText"))
            {
                if ((string?)text["title"] is { Length: > 0 } title)
                {
                    footer.Add(title.Trim());
                }
            }

            foreach (JsonObject cta in Blocks(kit.Id).Where(b => (string?)b["type"] == "cta"))
            {
                string? own = ((string?)cta["heading"])?.Trim();
                Assert.False(own is not null && footer.Contains(own), $"{kit.Id}: a CTA band repeats the footer's \"{own}\"");
            }
        }
    }

    private static IEnumerable<JsonObject> Descendants(JsonNode? node) => node switch
    {
        JsonObject o => new[] { o }.Concat(o.Select(p => p.Value).SelectMany(Descendants)),
        JsonArray a => a.SelectMany(Descendants),
        _ => [],
    };

    [Fact]
    public void EveryKitBlock_HasAKnownType()
    {
        foreach (StarterSiteBlueprint kit in Catalog.All)
        {
            foreach (string type in Types(kit.Id))
            {
                Assert.True(BlueprintValueConverter.BlockTypes.ContainsKey(type) || type.StartsWith("umbfy", StringComparison.Ordinal), $"{kit.Id}: {type}");
            }
        }
    }

    [Fact]
    public void LocalBusiness_ShowsTheMap_OnHomeAndAsTheContactBanner_WithAPhoneDock()
    {
        StarterSiteBlueprint kit = Catalog.Find("local-business")!;
        Assert.Equal("split", Variant(Blocks("local-business", kit.Home.Ref).Single(b => (string?)b["type"] == "map")));
        JsonObject banner = Blocks("local-business", "contact").First();
        Assert.Equal("map", (string?)banner["type"]);
        Assert.Equal("banner", Variant(banner));
        Assert.Contains("team", Types("local-business", "team"));
        Assert.Contains("process", Types("local-business", "treatments"));

        JsonObject dock = (JsonObject)kit.Home.Values["headerDesign"]!;
        Assert.Equal("tablet", (string?)dock["dock"]);
        Assert.Equal("phone", (string?)dock["dockAction"]);
        Assert.False(string.IsNullOrWhiteSpace((string?)kit.Home.Values["phone"]), "the Call entry needs the site's phone number");
    }

    [Theory]
    [InlineData("Treatments", "heart")]
    [InlineData("Our care", "heart")]
    [InlineData("Physiotherapy", "heart")]
    [InlineData("Services", "grid")]
    [InlineData("Careers", "users")]
    public void DockIcons_RecogniseCareWords(string label, string icon) =>
        Assert.Equal(icon, UMBFY.Umbraco.StarterKit.SiteBuilder.Header.BottomDock.GuessIcon(label, "/x/"));

    [Fact]
    public void Saas_ShowsACodeSample_AndCustomerStories()
    {
        JsonObject code = Blocks("saas", "features").Single(b => (string?)b["type"] == "code");
        Assert.Equal("javascript", CodeLayout.Language((string?)code["language"]));
        Assert.All(CodeLayout.Lines((string?)code["code"]), line => Assert.True(line.Length <= 72, line));
        Assert.Contains("caseStudy", Types("saas", "customers"));
    }

    [Fact]
    public void Consultant_UsesTeamCaseStudiesProcessAndMap()
    {
        Assert.Contains("team", Types("consultant", "about"));
        Assert.Contains("caseStudy", Types("consultant", "cases"));
        Assert.Contains("process", Types("consultant", "services"));
        Assert.Contains("map", Types("consultant", "contact"));
        Assert.DoesNotContain("cards", Types("consultant", "about"));
    }

    [Fact]
    public void BlankComponentLibrary_ShowsEveryNewBlock_WithAnApprovedEmbed()
    {
        string[] types = Types("blank", "component-library").ToArray();
        foreach (string type in new[] { "team", "process", "caseStudy", "countdown", "schedule", "map", "embed", "code", "instagram", "html", "siteMap", "heroSlider" })
        {
            Assert.Contains(type, types);
        }

        JsonObject embed = Blocks("blank", "component-library").Single(b => (string?)b["type"] == "embed");
        Assert.True(UmbfyEmbedPolicy.Defaults.Evaluate((string?)embed["embed"]).Allowed);
    }

    [Fact]
    public void Maps_HaveCoordinates_SoOpenStreetMapCanShowThem()
    {
        foreach (StarterSiteBlueprint kit in Catalog.All)
        {
            foreach (JsonObject map in Blocks(kit.Id).Where(b => (string?)b["type"] == "map"))
            {
                Assert.Matches(@"^-?\d+(\.\d+)?, ?-?\d+(\.\d+)?$", (string?)map["coordinates"]);
            }
        }
    }

    [Fact]
    public void PlainTextHeading_ReplacesTheSiteName()
    {
        BlueprintProperty grid = new(
            "blocks",
            BlueprintValueConverter.BlockGrid,
            [CtaKey],
            new Dictionary<Guid, BlueprintGridBlock> { [CtaKey] = new(CtaKey, null, new Dictionary<string, Guid>()) });
        BlueprintReferences refs = new("Acme", new DateTime(2026, 10, 1));
        JsonObject value = new BlueprintValueConverter(new Schema(), refs)
            .BuildGrid(grid, new JsonArray(JsonNode.Parse("""{ "type": "cta", "heading": "See {{siteName}} in action" }""")));

        JsonObject block = (JsonObject)value["contentData"]![0]!;
        JsonNode? heading = ((JsonArray)block["values"]!).OfType<JsonObject>().Single(v => (string?)v["alias"] == "heading")["value"];
        Assert.Equal("See Acme in action", (string?)heading);
    }

    private sealed class Schema : IBlueprintSchema
    {
        private readonly BlueprintContentType _cta = new(
            CtaKey,
            "umbfyCtaBanner",
            new Dictionary<string, BlueprintProperty>(StringComparer.Ordinal)
            {
                ["heading"] = new("heading", BlueprintValueConverter.PlainJson, [], new Dictionary<Guid, BlueprintGridBlock>()),
            });

        public BlueprintContentType? Get(string alias) => alias == _cta.Alias ? _cta : null;

        public BlueprintContentType? Get(Guid key) => key == CtaKey ? _cta : null;
    }
}
