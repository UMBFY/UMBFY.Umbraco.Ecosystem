using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Site;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Web;
using UMBFY.Umbraco.StarterKit.StarterSites;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class StarterSitesTests
{
    private static readonly EmbeddedStarterSiteCatalog Catalog = new();

    // ------------------------------------------------------------------ catalogue

    [Fact]
    public void Catalog_ShipsAllKits_BlankFirst()
    {
        string[] ids = Catalog.All.Select(k => k.Id).ToArray();
        Assert.Equal("blank", ids[0]);
        Assert.Equivalent(new[] { "blank", "agency", "saas", "local-business", "consultant" }, ids);
    }

    public static TheoryData<string> KitIds() => new(Catalog.All.Select(k => k.Id));

    [Theory]
    [MemberData(nameof(KitIds))]
    public void Kit_IsValid_AndEveryReferenceResolves(string id)
    {
        StarterSiteBlueprint kit = Catalog.Find(id)!;
        BlueprintValidationResult result = BlueprintParser.Validate(kit, ((IStarterSiteCatalog)Catalog).HasMedia);
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Errors));
        Assert.NotNull(kit.Preview);
        Assert.NotNull(Catalog.Template(kit.Preview!));
        Assert.Contains(BrandThemeIds.All.Append(StarterKitConstants.DefaultThemeId), t => t == kit.DefaultTheme);
    }

    [Fact]
    public void EveryBuiltInLook_HasADesignerPreset_SoImportedSitesGetAnEditableTheme()
    {
        foreach (string themeId in BrandThemeIds.All.Append(StarterKitConstants.DefaultThemeId))
        {
            ThemeRecipePreset? preset = ThemeRecipePresets.Find(themeId);
            Assert.NotNull(preset);
            ThemeBuildResult build = ThemeRecipeBuilder.Build(preset!.Recipe.Normalize(), "umbfy.design.test", preset.Name);
            Assert.DoesNotContain(build.Contrast, c => c.Blocking);
        }
    }

    [Theory]
    [MemberData(nameof(KitIds))]
    public void Kit_HasTheEssentialPages(string id)
    {
        StarterSiteBlueprint kit = Catalog.Find(id)!;
        string[] refs = kit.AllPages().Select(p => p.Ref).ToArray();
        Assert.Contains("contact", refs);
        Assert.Contains("privacy", refs);
        Assert.Contains("terms", refs);
        Assert.Contains("not-found", refs);
        Assert.Equal("$page:not-found", (string?)kit.Home.Values[SiteBuilderAliases.NotFoundPage]);

        // Legal pages and 404 stay out of the main menu; the 404 is not indexed.
        foreach (string hidden in new[] { "privacy", "terms", "not-found" })
        {
            BlueprintPage page = kit.AllPages().Single(p => p.Ref == hidden);
            Assert.True((bool?)page.Values[SiteBuilderAliases.HideFromNavigation]);
        }

        Assert.True((bool?)kit.AllPages().Single(p => p.Ref == "not-found").Values[SiteBuilderAliases.NoIndex]);

        // Every contact page has a working form.
        Assert.Contains(BlockTypesOf(kit.AllPages().Single(p => p.Ref == "contact").Blocks), t => t == "contactForm");
    }

    [Theory]
    [MemberData(nameof(KitIds))]
    public void Kit_UsesOnlyKnownBlockTypes(string id)
    {
        foreach (BlueprintPage page in Catalog.Find(id)!.AllPages())
        {
            foreach (string type in BlockTypesOf(page.Blocks))
            {
                Assert.True(BlueprintValueConverter.BlockTypes.ContainsKey(type), $"{page.Ref}: unknown block type '{type}'");
            }
        }
    }

    [Fact]
    public void AgencyAndSaas_WireAroundMarketingSections()
    {
        HashSet<string> agency = BlockTypesOf(Catalog.Find("agency")!.Home.Blocks).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("process", agency);
        Assert.Contains("caseStudy", agency);
        Assert.Contains(BlockTypesOf(Catalog.Find("agency")!.AllPages().Single(p => p.Ref == "about").Blocks), t => t == "team");

        HashSet<string> saas = BlockTypesOf(Catalog.Find("saas")!.Home.Blocks).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("countdown", saas);
        Assert.Contains("process", saas);
        Assert.Contains("schedule", saas);
    }

    [Theory]
    [MemberData(nameof(KitIds))]
    public void Kit_UsesOnlyKnownPageProperties(string id)
    {
        HashSet<string> page =
        [
            SiteBuilderAliases.MetaTitle, SiteBuilderAliases.MetaDescription, SiteBuilderAliases.SocialImage, SiteBuilderAliases.NoIndex,
            SiteBuilderAliases.NavigationTitle, SiteBuilderAliases.HideFromNavigation, SiteBuilderAliases.PageHeader, SiteBuilderAliases.PageFooter,
        ];
        HashSet<string> article =
        [
            .. page, SiteBuilderAliases.ArticleDate, SiteBuilderAliases.ArticleAuthor, SiteBuilderAliases.ArticleExcerpt,
            SiteBuilderAliases.ArticleImage, SiteBuilderAliases.ArticleBody,
        ];

        // Home's configuration values are written to the site's Website Settings by the importer.
        HashSet<string> home =
        [
            SiteBuilderAliases.MetaTitle, SiteBuilderAliases.MetaDescription, SiteBuilderAliases.SocialImage, SiteBuilderAliases.NoIndex,
            .. SiteBuilderAliases.SiteConfigurationProperties,
        ];

        foreach (BlueprintPage p in Catalog.Find(id)!.AllPages())
        {
            HashSet<string> allowed = p.Type switch
            {
                BlueprintPage.HomeType => home,
                BlueprintPage.ArticleType => article,
                _ => page,
            };
            foreach (string alias in p.Values.Select(v => v.Key))
            {
                Assert.True(allowed.Contains(alias), $"{p.Ref}: '{alias}' is not a {p.Type} property");
            }
        }
    }

    [Theory]
    [MemberData(nameof(KitIds))]
    public void Kit_SettingsNodesUseOnlyTheirOwnProperties(string id)
    {
        foreach (BlueprintSettingsNode node in Catalog.Find(id)!.SettingsNodes)
        {
            IReadOnlyList<string> allowed = node.Type switch
            {
                BlueprintSettingsNode.HeaderType => SiteBuilderAliases.HeaderProperties,
                BlueprintSettingsNode.FooterType => SiteBuilderAliases.FooterProperties,
                _ => SiteBuilderAliases.MenuProperties,
            };
            foreach (string alias in node.Values.Select(v => v.Key))
            {
                Assert.True(allowed.Contains(alias), $"{node.Ref}: '{alias}' is not a {node.Type} property");
            }
        }
    }

    [Theory]
    [MemberData(nameof(KitIds))]
    public void Kit_ShipsLandingHeaderAndMinimalFooter(string id)
    {
        StarterSiteBlueprint kit = Catalog.Find(id)!;
        Assert.Contains(kit.SettingsNodes, n => n.Type == BlueprintSettingsNode.HeaderType && (string?)n.Values[SiteBuilderAliases.HeaderVariant] == "landing");
        Assert.Contains(kit.SettingsNodes, n => n.Type == BlueprintSettingsNode.FooterType);
        Assert.NotNull(kit.Home.Values[SiteBuilderAliases.LegalLinks]);
    }

    [Fact]
    public void Validate_ReportsUnknownSettingsReferencesAndTypes()
    {
        JsonObject kit = new()
        {
            ["id"] = "t",
            ["name"] = "T",
            ["home"] = new JsonObject { ["name"] = "Home", ["values"] = new JsonObject { ["menu"] = "$settings:missing" } },
            ["settings"] = new JsonArray(
                new JsonObject { ["ref"] = "a", ["type"] = "menu", ["name"] = "A" },
                new JsonObject { ["ref"] = "a", ["type"] = "sidebar", ["name"] = "B", ["values"] = new JsonObject { ["x"] = new JsonObject { ["page"] = "nope" } } }),
        };

        BlueprintValidationResult result = BlueprintParser.Validate(BlueprintParser.Parse(kit));

        Assert.Contains(result.Errors, e => e.Contains("Duplicate settings ref 'a'", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("unknown type 'sidebar'", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("unknown settings '$settings:missing'", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("Settings 'a' links to unknown page 'nope'", StringComparison.Ordinal));
    }

    [Fact]
    public void SharedPages_AreMergedWithOverrides()
    {
        JsonObject shared = new() { ["privacy"] = new JsonObject { ["ref"] = "privacy", ["name"] = "Privacy", ["values"] = new JsonObject { ["noIndex"] = false } } };
        JsonObject kit = new()
        {
            ["id"] = "x",
            ["name"] = "X",
            ["home"] = new JsonObject { ["name"] = "Home", ["children"] = new JsonArray(new JsonObject { ["use"] = "privacy", ["name"] = "Privacyverklaring" }) },
        };

        StarterSiteBlueprint blueprint = BlueprintParser.Parse(kit, shared);
        BlueprintPage privacy = blueprint.Home.Children.Single();
        Assert.Equal("privacy", privacy.Ref);
        Assert.Equal("Privacyverklaring", privacy.Name);
        Assert.False((bool?)privacy.Values["noIndex"]);
    }

    [Fact]
    public void Validate_ReportsBrokenReferences()
    {
        JsonObject kit = new()
        {
            ["id"] = "x",
            ["name"] = "X",
            ["home"] = new JsonObject
            {
                ["name"] = "Home",
                ["values"] = new JsonObject { ["logo"] = "$media:missing" },
                ["blocks"] = new JsonArray(new JsonObject { ["type"] = "cta", ["buttons"] = new JsonArray(new JsonObject { ["label"] = "Go", ["page"] = "nowhere" }) }),
            },
        };

        BlueprintValidationResult result = BlueprintParser.Validate(BlueprintParser.Parse(kit));
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("$media:missing", StringComparison.Ordinal));
        Assert.Contains(result.Errors, e => e.Contains("nowhere", StringComparison.Ordinal));
    }

    [Fact]
    public void CreatingAWebsite_LeavesOutUmbracosMessageHeader()
    {
        // Filters run in this order before the action and in reverse after it, so a lower order has the last word.
        object[] filters = typeof(Api.StarterSitesController).GetCustomAttributes(inherit: true);
        Api.WithoutEventMessagesAttribute filter = Assert.Single(filters.OfType<Api.WithoutEventMessagesAttribute>());
        var umbraco = Assert.Single(
            filters.OfType<Microsoft.AspNetCore.Mvc.Filters.IOrderedFilter>(),
            f => f.GetType().Name == "AppendEventMessagesAttribute");
        Assert.True(umbraco.Order > filter.Order);

        Microsoft.AspNetCore.Http.DefaultHttpContext http = new();
        http.Response.Headers[Api.WithoutEventMessagesAttribute.Header] = "[]";
        filter.OnActionExecuted(new(
            new(http, new(), new()), [], controller: null!));
        Assert.False(http.Response.Headers.ContainsKey(Api.WithoutEventMessagesAttribute.Header));
    }

    // ------------------------------------------------------------------ value conversion

    private static readonly Guid HeroKey = Guid.NewGuid();
    private static readonly Guid HeroSettingsKey = Guid.NewGuid();
    private static readonly Guid ColumnsKey = Guid.NewGuid();
    private static readonly Guid ButtonKey = Guid.NewGuid();
    private static readonly Guid LeftArea = Guid.NewGuid();
    private static readonly Guid MenuItemKey = Guid.NewGuid();
    private static readonly Guid MenuSubItemKey = Guid.NewGuid();
    private static readonly Guid FeatureItemKey = Guid.NewGuid();
    private static readonly Guid TestimonialItemKey = Guid.NewGuid();
    private static readonly Guid PricingPlanKey = Guid.NewGuid();
    private static readonly Guid VideoKey = Guid.NewGuid();

    private sealed class FakeSchema : IBlueprintSchema
    {
        private readonly BlueprintContentType[] _types;

        public FakeSchema()
        {
            BlueprintProperty buttons = new("buttons", BlueprintValueConverter.BlockList, [ButtonKey], new Dictionary<Guid, BlueprintGridBlock>());
            _types =
            [
                new(HeroKey, "umbfyHero", Props(
                    P("heading", "Umbraco.TextBox"), P("description", "Umbraco.TextArea"), P("media", BlueprintValueConverter.MediaPicker), buttons)),
                new(HeroSettingsKey, "umbfyHeroSettings", Props(P("variant", BlueprintValueConverter.Dropdown), P("background", BlueprintValueConverter.PlainJson))),
                new(ColumnsKey, "umbfyTwoColumns", Props()),
                new(ButtonKey, "umbfyButton", Props(P("link", BlueprintValueConverter.MultiUrlPicker), P("styleVariant", BlueprintValueConverter.PlainJson), P("iconKey", "Umbraco.Plain.String"))),
                new(FeatureItemKey, "umbfyFeatureItem", Props(P("title", "Umbraco.TextBox"), P("iconKey", "Umbraco.Plain.String"), P("description", "Umbraco.TextArea"))),
                new(TestimonialItemKey, "umbfyTestimonialItem", Props(
                    P("quote", "Umbraco.TextArea"), P("authorName", "Umbraco.TextBox"), P("organization", "Umbraco.TextBox"), P("rating", BlueprintValueConverter.Integer))),
                new(PricingPlanKey, "umbfyPricingPlan", Props(
                    P("name", "Umbraco.TextBox"), P("billingPeriod", "Umbraco.TextBox"), P("currencyCode", "Umbraco.TextBox"), P("features", "Umbraco.TextArea"))),
                new(VideoKey, "umbfyVideoEmbed", Props(P("heading", "Umbraco.TextBox"), P("sourceUrl", "Umbraco.TextBox"))),
                new(MenuSubItemKey, "umbfyMenuSubItem", Props(
                    P("label", "Umbraco.TextBox"), P("link", BlueprintValueConverter.MultiUrlPicker), P("description", "Umbraco.TextBox"), P("icon", "Umbraco.Plain.String"))),
                new(MenuItemKey, "umbfyMenuItem", Props(
                    P("label", "Umbraco.TextBox"), P("link", BlueprintValueConverter.MultiUrlPicker), P("megaMenu", BlueprintValueConverter.Boolean),
                    new BlueprintProperty("children", BlueprintValueConverter.BlockList, [MenuSubItemKey], new Dictionary<Guid, BlueprintGridBlock>()))),
                new(Guid.NewGuid(), "umbfyMenu", Props(
                    new BlueprintProperty("menuItems", BlueprintValueConverter.BlockList, [MenuItemKey], new Dictionary<Guid, BlueprintGridBlock>()),
                    P("menu", BlueprintValueConverter.MultiNodeTreePicker))),
                new(Guid.NewGuid(), "umbfyArticle", Props(
                    P("publishDate", BlueprintValueConverter.DateTimeEditor), P("bodyText", BlueprintValueConverter.RichText), P("related", BlueprintValueConverter.ContentPicker))),
            ];
        }

        public static BlueprintProperty Grid { get; } = new(
            "blocks",
            BlueprintValueConverter.BlockGrid,
            [HeroKey, ColumnsKey, VideoKey],
            new Dictionary<Guid, BlueprintGridBlock>
            {
                [HeroKey] = new(HeroKey, HeroSettingsKey, new Dictionary<string, Guid>()),
                [ColumnsKey] = new(ColumnsKey, null, new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase) { ["left"] = LeftArea }),
                [VideoKey] = new(VideoKey, null, new Dictionary<string, Guid>()),
            });

        public static BlueprintProperty FeatureItems { get; } = new(
            "items", BlueprintValueConverter.BlockList, [FeatureItemKey], new Dictionary<Guid, BlueprintGridBlock>());

        public static BlueprintProperty TestimonialItems { get; } = new(
            "items", BlueprintValueConverter.BlockList, [TestimonialItemKey], new Dictionary<Guid, BlueprintGridBlock>());

        public static BlueprintProperty PricingPlans { get; } = new(
            "plans", BlueprintValueConverter.BlockList, [PricingPlanKey], new Dictionary<Guid, BlueprintGridBlock>());

        public BlueprintContentType? Get(string alias) => _types.FirstOrDefault(t => t.Alias == alias);

        public BlueprintContentType? Get(Guid key) => _types.FirstOrDefault(t => t.Key == key);

        private static BlueprintProperty P(string alias, string editor) => new(alias, editor, [], new Dictionary<Guid, BlueprintGridBlock>());

        private static IReadOnlyDictionary<string, BlueprintProperty> Props(params BlueprintProperty[] props) =>
            props.ToDictionary(p => p.Alias, StringComparer.Ordinal);
    }

    private static (BlueprintValueConverter Converter, BlueprintReferences Refs) Converter()
    {
        BlueprintReferences refs = new("Acme", new DateTime(2026, 10, 1, 15, 30, 0));
        refs.Pages["contact"] = Guid.Parse("11111111-1111-1111-1111-111111111111");
        refs.PageNames["contact"] = "Contact";
        refs.Media["hero"] = Guid.Parse("22222222-2222-2222-2222-222222222222");
        return (new BlueprintValueConverter(new FakeSchema(), refs), refs);
    }

    [Fact]
    public void BuildGrid_CreatesContentSettingsAreasAndExpose()
    {
        (BlueprintValueConverter converter, BlueprintReferences refs) = Converter();
        JsonArray blocks = (JsonArray)JsonNode.Parse("""
            [
              { "type": "hero", "heading": "Hi {{siteName}}", "media": "$media:hero",
                "buttons": [ { "label": "Talk", "page": "contact", "style": "outline", "icon": "mail" }, { "label": "Start", "page": "contact" }, { "label": "Go", "page": "contact", "style": "primary" } ],
                "settings": { "variant": "split-left", "background": { "kind": "semantic", "colorTokenId": "color.primary" } } },
              { "type": "twoColumns", "areas": { "left": [ { "type": "hero", "heading": "Nested" } ] } }
            ]
            """)!;

        JsonObject grid = converter.BuildGrid(FakeSchema.Grid, blocks);
        Assert.Empty(refs.Warnings);

        JsonArray layout = (JsonArray)grid["layout"]!["Umbraco.BlockGrid"]!;
        Assert.Equal(2, layout.Count);
        Assert.NotNull(layout[0]!["settingsKey"]);
        Assert.Equal(LeftArea.ToString(), (string?)layout[1]!["areas"]![0]!["key"]);
        Assert.Single((JsonArray)layout[1]!["areas"]![0]!["items"]!);

        JsonArray content = (JsonArray)grid["contentData"]!;
        Assert.Equal(3, content.Count);
        Assert.Equal(3, ((JsonArray)grid["expose"]!).Count);

        JsonObject hero = (JsonObject)content[0]!;
        JsonNode? Value(JsonObject element, string alias) =>
            ((JsonArray)element["values"]!).OfType<JsonObject>().First(v => (string?)v["alias"] == alias)["value"];

        Assert.Equal("Hi Acme", (string?)Value(hero, "heading"));
        Assert.Equal("22222222-2222-2222-2222-222222222222", (string?)Value(hero, "media")![0]!["mediaKey"]);

        // Button shorthand → nested block list with a document link + style value.
        JsonObject buttons = (JsonObject)Value(hero, "buttons")!;
        JsonObject button = (JsonObject)buttons["contentData"]![0]!;
        JsonObject link = (JsonObject)Value(button, "link")![0]!;
        Assert.Equal("document", (string?)link["type"]);
        Assert.Equal("11111111-1111-1111-1111-111111111111", (string?)link["unique"]);
        Assert.Equal("Talk", (string?)link["name"]);
        JsonObject style = (JsonObject)Value(button, "styleVariant")!;
        Assert.Equal("outline", (string?)style["variant"]);
        Assert.Equal("preset", (string?)style["mode"]);
        Assert.Equal("mail", (string?)Value(button, "iconKey"));

        // The main button (no look, or Primary) is seeded as Theme default, the Base Button the Theme designer edits.
        foreach (int i in new[] { 1, 2 })
        {
            JsonObject seeded = (JsonObject)Value((JsonObject)buttons["contentData"]![i]!, "styleVariant")!;
            Assert.Equal("inherit", (string?)seeded["mode"]);
            Assert.Null(seeded["variant"]);
        }

        JsonObject settings = (JsonObject)grid["settingsData"]![0]!;
        Assert.Equal("[\"split-left\"]", (string?)Value(settings, "variant"));
        Assert.NotNull(Value(settings, "background")!["schemaVersion"]);
    }

    [Fact]
    public void BuildGrid_ResolvesMediaReferencesInsideBackgroundSettings()
    {
        (BlueprintValueConverter converter, BlueprintReferences refs) = Converter();
        JsonArray blocks = (JsonArray)JsonNode.Parse("""
            [
              { "type": "hero", "heading": "Parallax",
                "settings": { "background": { "kind": "media", "mediaKey": "$media:hero", "mobileMediaKey": "$media:missing", "fit": "cover" } } }
            ]
            """)!;

        JsonObject grid = converter.BuildGrid(FakeSchema.Grid, blocks);

        JsonObject settings = (JsonObject)grid["settingsData"]![0]!;
        JsonObject background = (JsonObject)((JsonArray)settings["values"]!).OfType<JsonObject>().First(v => (string?)v["alias"] == "background")["value"]!;
        Assert.Equal("22222222-2222-2222-2222-222222222222", (string?)background["mediaKey"]);
        Assert.Null(background["mobileMediaKey"]);
        Assert.Contains(refs.Warnings, w => w.Contains("$media:missing", StringComparison.Ordinal));
        Assert.NotNull(System.Text.Json.JsonSerializer.Deserialize<UMBFY.Umbraco.StarterKit.PropertyEditors.BackgroundStyleValue>(
            background.ToJsonString(), UMBFY.Umbraco.StarterKit.PropertyEditors.PropertyEditorJson.Options));
    }

    [Fact]
    public void Converter_ExpandsMarketingKitShorthands()
    {
        (BlueprintValueConverter converter, BlueprintReferences refs) = Converter();
        JsonNode? Value(JsonObject element, string alias) =>
            ((JsonArray)element["values"]!).OfType<JsonObject>().First(v => (string?)v["alias"] == alias)["value"];

        JsonObject features = converter.BuildList(FakeSchema.FeatureItems, (JsonArray)JsonNode.Parse("""
            [{ "title": "Fast", "icon": "bolt", "description": "Ship quickly" }]
            """)!);
        Assert.Empty(refs.Warnings);
        Assert.Equal("bolt", (string?)Value((JsonObject)features["contentData"]![0]!, "iconKey"));

        JsonObject quotes = converter.BuildList(FakeSchema.TestimonialItems, (JsonArray)JsonNode.Parse("""
            [{ "quote": "Great.", "name": "Sam", "organisation": "Contoso", "rating": 5 }]
            """)!);
        Assert.Empty(refs.Warnings);
        JsonObject quote = (JsonObject)quotes["contentData"]![0]!;
        Assert.Equal("Sam", (string?)Value(quote, "authorName"));
        Assert.Equal("Contoso", (string?)Value(quote, "organization"));

        JsonObject plans = converter.BuildList(FakeSchema.PricingPlans, (JsonArray)JsonNode.Parse("""
            [{ "name": "Team", "period": "month", "currency": "EUR", "features": ["A", "B"] }]
            """)!);
        Assert.Empty(refs.Warnings);
        JsonObject plan = (JsonObject)plans["contentData"]![0]!;
        Assert.Equal("month", (string?)Value(plan, "billingPeriod"));
        Assert.Equal("EUR", (string?)Value(plan, "currencyCode"));
        Assert.Equal("A\nB", (string?)Value(plan, "features"));

        JsonObject grid = converter.BuildGrid(FakeSchema.Grid, (JsonArray)JsonNode.Parse("""
            [{ "type": "video", "heading": "Demo", "url": "https://www.youtube.com/embed/x", "provider": "youtube" }]
            """)!);
        Assert.Empty(refs.Warnings);
        Assert.Equal("https://www.youtube.com/embed/x", (string?)Value((JsonObject)grid["contentData"]![0]!, "sourceUrl"));
    }

    [Fact]
    public void Converter_ExpandsMenuItemsAndResolvesSettingsReferences()
    {
        (BlueprintValueConverter converter, BlueprintReferences refs) = Converter();
        refs.Settings["main-menu"] = Guid.Parse("33333333-3333-3333-3333-333333333333");
        BlueprintContentType menu = new FakeSchema().Get("umbfyMenu")!;

        Assert.Equal("umb://document/33333333333333333333333333333333", converter.DocumentValue(menu.Properties["menu"], "$settings:main-menu"));
        Assert.Equal(
            "umb://document/33333333333333333333333333333333,umb://document/11111111111111111111111111111111",
            converter.DocumentValue(menu.Properties["menu"], JsonNode.Parse("""["$settings:main-menu", "$page:contact"]""")));
        Assert.Null(converter.DocumentValue(menu.Properties["menu"], "$settings:nope"));
        Assert.Contains(refs.Warnings, w => w.Contains("$settings:nope", StringComparison.Ordinal));
        refs.Warnings.Clear();

        string stored = (string)converter.DocumentValue(menu.Properties["menuItems"], JsonNode.Parse("""
            [
              { "label": "Product", "megaMenu": true, "children": [ { "label": "Talk to us", "page": "contact", "description": "Sales", "icon": "mail" } ] },
              { "label": "Docs", "url": "https://example.com/docs" }
            ]
            """))!;
        Assert.Empty(refs.Warnings);

        JsonNode? Value(JsonNode element, string alias) =>
            ((JsonArray)element["values"]!).OfType<JsonObject>().FirstOrDefault(v => (string?)v["alias"] == alias)?["value"];

        JsonArray items = (JsonArray)JsonNode.Parse(stored)!["contentData"]!;
        Assert.Equal(2, items.Count);
        Assert.Equal("Product", (string?)Value(items[0]!, "label"));
        Assert.Null(Value(items[0]!, "link")); // a heading that only opens its submenu
        Assert.True((bool?)Value(items[0]!, "megaMenu"));

        JsonObject child = (JsonObject)Value(items[0]!, "children")!["contentData"]![0]!;
        Assert.Equal("Sales", (string?)Value(child, "description"));
        Assert.Equal("mail", (string?)Value(child, "icon"));
        Assert.Equal("11111111-1111-1111-1111-111111111111", (string?)Value(child, "link")![0]!["unique"]);
        Assert.Equal("https://example.com/docs", (string?)Value(items[1]!, "link")![0]!["url"]);
    }

    [Fact]
    public void Converter_HandlesDatesRichTextPickersAndExternalLinks()
    {
        (BlueprintValueConverter converter, BlueprintReferences refs) = Converter();
        BlueprintContentType article = new FakeSchema().Get("umbfyArticle")!;

        Assert.Equal(new DateTime(2026, 9, 17), converter.DocumentValue(article.Properties["publishDate"], "$date:-14"));
        string rte = (string)converter.DocumentValue(article.Properties["bodyText"], "<p>Hello</p>")!;
        Assert.Equal("<p>Hello</p>", (string?)JsonNode.Parse(rte)!["markup"]);
        Assert.Equal("umb://document/11111111111111111111111111111111", converter.DocumentValue(article.Properties["related"], "$page:contact"));

        BlueprintProperty links = new FakeSchema().Get("umbfyButton")!.Properties["link"];
        JsonArray external = (JsonArray)converter.ElementValue(links, JsonNode.Parse("""{ "label": "Docs", "url": "https://example.com/a#b", "newTab": true }"""))!;
        Assert.Equal("external", (string?)external[0]!["type"]);
        Assert.Equal("https://example.com/a", (string?)external[0]!["url"]);
        Assert.Equal("#b", (string?)external[0]!["queryString"]);
        Assert.Equal("_blank", (string?)external[0]!["target"]);
        Assert.Empty(refs.Warnings);
    }

    [Fact]
    public void Converter_WarnsInsteadOfFailing_ForUnknownBlocksAndProperties()
    {
        (BlueprintValueConverter converter, BlueprintReferences refs) = Converter();
        JsonArray blocks = (JsonArray)JsonNode.Parse("""[ { "type": "carousel3d" }, { "type": "hero", "heading": "x", "typo": 1 } ]""")!;
        JsonObject grid = converter.BuildGrid(FakeSchema.Grid, blocks);
        Assert.Single((JsonArray)grid["layout"]!["Umbraco.BlockGrid"]!);
        Assert.Contains(refs.Warnings, w => w.Contains("carousel3d", StringComparison.Ordinal));
        Assert.Contains(refs.Warnings, w => w.Contains("typo", StringComparison.Ordinal));
    }

    [Fact]
    public void Converter_JoinsStringArrays_ForTextEditors()
    {
        (BlueprintValueConverter converter, _) = Converter();
        BlueprintProperty features = new("features", "Umbraco.TextArea", [], new Dictionary<Guid, BlueprintGridBlock>());
        JsonNode? joined = converter.ElementValue(features, JsonNode.Parse("""["3 projects","Community support"]"""));
        Assert.Equal("3 projects\nCommunity support", joined?.GetValue<string>());
        Assert.DoesNotContain("System.Collections", joined?.ToString() ?? string.Empty, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("www.example.com", "www.example.com")]
    [InlineData("https://Example.com/", "example.com")]
    [InlineData("localhost:5000", "localhost:5000")]
    [InlineData("example.com/path", null)]
    [InlineData("bad host", null)]
    [InlineData("javascript:alert(1)", null)]
    public void NormalizeHost_AcceptsOnlyHostNames(string input, string? expected) =>
        Assert.Equal(expected, StarterSiteImporter.NormalizeHost(input));

    // ------------------------------------------------------------------ themes + svg

    public static TheoryData<string> BrandThemes() => new(BrandThemeIds.All);

    [Theory]
    [MemberData(nameof(BrandThemes))]
    public void BrandTheme_IsValid_AndReadable(string id)
    {
        ThemeDefinition theme = BrandThemeProvider.All().Single(t => t.Metadata.Id == id);
        ThemeConfigurationValidationResult result = new ThemeConfigurationValidator(new DesignTokenValidator()).Validate(theme.Configuration);
        Assert.True(result.IsValid, string.Join("; ", result.Errors));

        ColorPalette colors = theme.Configuration.Tokens.Colors;
        Assert.True(CssValueValidation.MeetsWcagAaNormalText(colors.ResolvedButtons.PrimaryForeground, colors.ResolvedBrand.Primary), "button text on primary");
        Assert.True(CssValueValidation.MeetsWcagAaNormalText(colors.ResolvedText.Primary, colors.ResolvedSurfaces.Page), "body text on page");
        Assert.True(CssValueValidation.MeetsWcagAaNormalText(colors.ResolvedText.Link, colors.ResolvedSurfaces.Page), "links on page");
        Assert.True(CssValueValidation.MeetsWcagAaNormalText(colors.ResolvedText.Inverse, colors.ResolvedSurfaces.Inverse), "inverse text");
    }

    [Fact]
    public void SvgTemplates_EscapeValues_AndUseThemeColours()
    {
        ThemeDefinition studio = BrandThemeProvider.Studio();
        string svg = SvgTemplates.Render(
            Catalog.Template("logo.svg")!,
            SvgTemplates.ThemeVariables(studio, "Tom & Jerry <Studio>"));
        Assert.Contains("Tom &amp; Jerry &lt;Studio&gt;", svg, StringComparison.Ordinal);
        Assert.Contains(studio.Configuration.Tokens.Colors.ResolvedBrand.Primary, svg, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", svg, StringComparison.Ordinal);
        Assert.Equal("TJ", SvgTemplates.Initials("Tom Jerry"));
        Assert.Equal("AC", SvgTemplates.Initials("acme"));
    }

    [Fact]
    public void EveryTemplate_RendersToWellFormedSvg()
    {
        IReadOnlyDictionary<string, string> vars = SvgTemplates.ThemeVariables(BrandThemeProvider.Launch(), "Acme");
        foreach (string name in Catalog.All.SelectMany(k => k.Media.Select(m => m.Template).Append(k.Preview!)).Distinct().Where(t => !StarterMediaFiles.IsPhoto(t)))
        {
            string svg = SvgTemplates.Render(Catalog.Template(name)!, vars, new Dictionary<string, string> { ["label"] = "X", ["initials"] = "AB" });
            System.Xml.Linq.XDocument.Parse(svg);
            Assert.DoesNotContain("<script", svg, StringComparison.OrdinalIgnoreCase);
        }
    }

    // ------------------------------------------------------------------ contact form

    [Fact]
    public void ContactFormValidator_RequiresNameEmailMessageAndConsent()
    {
        IReadOnlyDictionary<string, string> errors = ContactFormValidator.Validate(new ContactFormInput("", "not-an-email", null, null, null, "", false), requireConsent: true);
        Assert.Equal(
            new[] { ContactFormFields.Name, ContactFormFields.Email, ContactFormFields.Message, ContactFormFields.Consent }.Order(),
            errors.Keys.Order());
        Assert.Empty(ContactFormValidator.Validate(new ContactFormInput("Ann", "ann@example.com", null, null, null, "Hello", false), requireConsent: false));
        Assert.Contains(ContactFormFields.Message, ContactFormValidator.Validate(new ContactFormInput("Ann", "ann@example.com", null, null, null, new string('x', 5001), true), true).Keys);
    }

    [Theory]
    [InlineData("a@example.com", true)]
    [InlineData("a@localhost", false)]
    [InlineData("a b@example.com", false)]
    [InlineData("Ann <a@example.com>", false)]
    [InlineData("a@example.com\r\nBcc: x@evil.com", false)]
    public void IsEmail_RejectsDisplayNamesAndHeaderInjection(string value, bool expected) =>
        Assert.Equal(expected, ContactFormValidator.IsEmail(value));

    [Fact]
    public void Recipients_SplitsAndDropsInvalidAddresses() =>
        Assert.Equal(new[] { "a@example.com", "b@example.org" }, ContactFormValidator.Recipients("a@example.com; nope, b@example.org;A@example.com"));

    [Fact]
    public void TimingToken_RejectsFastTamperedAndForeignSubmissions()
    {
        MutableTime time = new(new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero));
        ContactFormTimingTokens tokens = new(new EphemeralDataProtectionProvider(), time);
        Guid page = Guid.NewGuid();
        Guid block = Guid.NewGuid();
        string token = tokens.Issue(page, block);

        Assert.Equal(TimingTokenResult.TooFast, tokens.Validate(token, page, block, 3));
        time.Now = time.Now.AddSeconds(10);
        Assert.Equal(TimingTokenResult.Valid, tokens.Validate(token, page, block, 3));
        Assert.Equal(TimingTokenResult.Invalid, tokens.Validate(token, page, Guid.NewGuid(), 3));
        Assert.Equal(TimingTokenResult.Invalid, tokens.Validate(token + "x", page, block, 3));
        Assert.Equal(TimingTokenResult.Invalid, tokens.Validate(null, page, block, 3));
        time.Now = time.Now.AddDays(2);
        Assert.Equal(TimingTokenResult.Expired, tokens.Validate(token, page, block, 3));
    }

    [Fact]
    public void Clean_StripsControlCharacters()
    {
        Assert.Equal("Ann", ContactFormSubmissionHandler.Clean("  A\u0000nn\r\n "));
        Assert.Equal("line 1\nline 2", ContactFormSubmissionHandler.Clean("line 1\nline 2\u0007", keepNewLines: true));
        Assert.Null(ContactFormSubmissionHandler.Clean("   "));
    }

    [Fact]
    public void EmailBody_IsHtmlEncoded()
    {
        FormSubmission submission = new(Guid.NewGuid(), DateTime.UtcNow, Guid.Empty, Guid.Empty, Guid.Empty, "Contact", "<b>Eve</b>",
            "eve@example.com", null, null, null, "Hi<script>alert(1)</script>\nthere", false, FormSubmissionStatus.Pending);
        string body = ContactFormSubmissionHandler.BuildBody(submission, "Acme & Co");
        Assert.DoesNotContain("<script>", body, StringComparison.Ordinal);
        Assert.Contains("&lt;b&gt;Eve&lt;/b&gt;", body, StringComparison.Ordinal);
        Assert.Contains("Acme &amp; Co", body, StringComparison.Ordinal);
        Assert.Contains("<br>there", body, StringComparison.Ordinal);
    }

    [Fact]
    public void ContactFormMarkup_IsAccessibleAndProtected()
    {
        ContactFormRenderModel model = new(
            "Say hello", "We reply fast.", ShowPhone: true, ShowCompany: false, ShowSubject: false,
            "I agree", "/privacy/", "Privacy", "Send", "Thanks!", ContactFormFields.Endpoint,
            Guid.NewGuid(), Guid.NewGuid(), "__RequestVerificationToken", "csrf-token", "timing", "split",
            "umbfy-block umbfy-component--contact-form", null, "contact", "b123", ShowSuccess: false, ShowError: false, IsPreview: false, DeliveryConfigured: true);
        string html = new SiteBuilderMarkupRenderer().RenderContactForm(model);

        Assert.Contains("name=\"__RequestVerificationToken\" value=\"csrf-token\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"" + ContactFormFields.Honeypot + "\" tabindex=\"-1\"", html, StringComparison.Ordinal);
        Assert.Contains("<label for=\"b123-email\">", html, StringComparison.Ordinal);
        Assert.Contains("type=\"email\" autocomplete=\"email\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"phone\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"company\"", html, StringComparison.Ordinal);
        Assert.Contains("type=\"checkbox\" id=\"b123-consent\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"contact\"", html, StringComparison.Ordinal);

        string sent = new SiteBuilderMarkupRenderer().RenderContactForm(model with { ShowSuccess = true });
        Assert.Contains("Thanks!", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("<form", sent, StringComparison.Ordinal);
    }

    [Fact]
    public void SubmissionCsv_NeutralisesFormulas()
    {
        FormSubmission s = new(Guid.NewGuid(), new DateTime(2026, 1, 2, 3, 4, 0), Guid.Empty, Guid.Empty, Guid.Empty, "Form", "=HYPERLINK(\"x\")",
            "a@example.com", "+31 6", null, null, "He said \"hi\"", true, FormSubmissionStatus.Sent);
        string csv = FormSubmissionCsv.Write([s]);
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\")\"", csv, StringComparison.Ordinal);
        Assert.Contains("\"'+31 6\"", csv, StringComparison.Ordinal);
        Assert.Contains("\"He said \"\"hi\"\"\"", csv, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ SEO + images + article

    [Fact]
    public void Robots_PointsAtTheSitemap() =>
        Assert.Equal("User-agent: *\nDisallow: /umbraco/\nAllow: /\n\nSitemap: https://example.com/sitemap.xml\n", SiteEssentialsEndpoints.BuildRobots("https://example.com/"));

    [Fact]
    public void Sitemap_IsValidXml_WithEscapedUrls()
    {
        string xml = SiteEssentialsEndpoints.BuildSitemap([("https://example.com/a?x=1&y=2", new DateTime(2026, 5, 4)), ("https://example.com/", null)]);
        System.Xml.Linq.XDocument doc = System.Xml.Linq.XDocument.Parse(xml);
        Assert.Contains("encoding=\"utf-8\"", xml, StringComparison.Ordinal);
        Assert.Equal(2, doc.Root!.Elements().Count());
        Assert.Contains("&amp;y=2", xml, StringComparison.Ordinal);
        Assert.Contains("<lastmod>2026-05-04</lastmod>", xml, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/media/abc/photo.jpg", true)]
    [InlineData("/media/abc/photo.PNG", true)]
    [InlineData("/media/abc/logo.svg", false)]
    [InlineData("/media/abc/photo.jpg?width=200", false)]
    [InlineData("https://cdn.example.com/photo.jpg", false)]
    [InlineData(null, false)]
    public void ResponsiveImages_OnlyForLocalRasterMedia(string? url, bool expected) =>
        Assert.Equal(expected, ResponsiveImages.SrcSet(url) is not null);

    [Fact]
    public void ResponsiveImages_UseTheSiteImageUrlGenerator_SoHmacSignedUrlsWork()
    {
        // Sites with Umbraco:CMS:Imaging:HMACSecretKey reject unsigned resize URLs (400): the generator signs them.
        Assert.Equal("/media/a/b.jpg?width=480&hmac=abc",
            ResponsiveImages.WidthUrl("/media/a/b.jpg", 480, (url, width) => url + "?width=" + width + "&hmac=abc"));
        Assert.Equal("/media/a/b.jpg?width=480", ResponsiveImages.WidthUrl("/media/a/b.jpg", 480, null));
        Assert.Equal("/media/a/b.jpg?width=480", ResponsiveImages.WidthUrl("/media/a/b.jpg", 480, (_, _) => null));
    }

    [Fact]
    public void ResponsiveImages_RespectTheOriginalWidth()
    {
        Assert.Equal("/media/a.jpg?width=480 480w, /media/a.jpg?width=768 768w", ResponsiveImages.SrcSet("/media/a.jpg", 800));
        Assert.Contains("sizes=\"" + System.Net.WebUtility.HtmlEncode(ResponsiveImages.Half) + "\"", ResponsiveImages.Attributes("/media/a.jpg", ResponsiveImages.Half), StringComparison.Ordinal);
    }

    [Fact]
    public void ReadingTime_RoundsUp_AndIgnoresMarkup()
    {
        Assert.Equal(1, UmbfyArticleFactory.ReadingMinutes(null));
        Assert.Equal(2, UmbfyArticleFactory.ReadingMinutes("<p>" + string.Join(' ', Enumerable.Repeat("word", 300)) + "</p>"));
    }

    [Fact]
    public void ArticleStructuredData_IsSafeToEmbed()
    {
        UmbfyArticle article = new("Hi </script><script>alert(1)</script>", new DateTime(2026, 2, 3), "3 February 2026", "Ann", "Sum", null, "<p>x</p>", 1, null, null);
        string json = article.StructuredData("https://example.com/hi", "Acme", null);
        Assert.DoesNotContain("</script>", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"datePublished\":\"2026-02-03\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"image\"", json, StringComparison.Ordinal);
    }

    private static IEnumerable<string> BlockTypesOf(JsonArray blocks)
    {
        foreach (JsonObject block in blocks.OfType<JsonObject>())
        {
            if ((string?)block["type"] is { } type)
            {
                yield return type;
            }

            foreach (JsonNode? area in (block["areas"] as JsonObject)?.Select(kv => kv.Value) ?? [])
            {
                foreach (string nested in BlockTypesOf(area as JsonArray ?? []))
                {
                    yield return nested;
                }
            }
        }
    }

    private sealed class MutableTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
