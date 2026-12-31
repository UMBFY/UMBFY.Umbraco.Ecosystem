using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Umbraco.Cms.Core.Models.PublishedContent;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class SiteBuilderTests
{
    private const string Pev = "umbfy.starterkit.property-editor-value/1";

    private static ComponentRegistry Registry()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        return registry;
    }

    private static (BlockMappingServices Services, FakeMediaResolver Media) Services()
    {
        FakeMediaResolver media = new();
        UmbfyLinkResolver links = new();
        ComponentVariantResolver variants = new();
        BlockMappingServices services = new(
            Registry(),
            new BlockAppearanceMapper(media, variants),
            new ButtonGroupResolver(links, new PropertyEditorValueValidator()),
            links,
            media);
        return (services, media);
    }

    private static UmbfyRenderContext RenderContext(bool preview = false)
    {
        DesignTokenValidator tokenValidator = new();
        ThemeConfigurationValidator validator = new(tokenValidator);
        ThemeRegistry registry = new(validator);
        registry.Register(NeutralTestTheme.Create());
        EffectiveTheme theme = new ThemeInheritanceResolver(registry, validator).ResolveEffective(StarterKitConstants.DefaultThemeId);
        return new UmbfyRenderContext(theme, null, "en-US", preview);
    }

    private static UmbfyBlockContext Block(IPublishedElement content, IPublishedElement? settings = null, Dictionary<string, string>? areas = null, bool preview = false) =>
        new(content, settings, Guid.NewGuid(), RenderContext(preview), areas ?? []);

    private static MarketingBlockMapper Marketing(BlockMappingServices services) =>
        new(services, new MarketingMarkupRenderer(new FoundationMarkupRenderer(), new UmbfyLinkResolver()));

    private static JsonObject Json(params (string Key, object? Value)[] props)
    {
        JsonObject node = new() { ["schemaVersion"] = Pev };
        foreach ((string key, object? value) in props)
        {
            node[key] = JsonValue.Create(value);
        }

        return node;
    }

    // ------------------------------------------------------------------ PublishedValues

    [Fact]
    public void PublishedValues_ReadTolerantly()
    {
        IPublishedElement e = Fake.Element("x",
            ("text", "  Hello  "),
            ("empty", "   "),
            ("dropdown", new[] { "icon-top" }),
            ("flag", 1),
            ("flagText", "true"),
            ("number", "42"),
            ("json", "{\"schemaVersion\":\"" + Pev + "\",\"mode\":\"preset\",\"preset\":\"compact\"}"),
            ("badJson", "{ not json"),
            ("unsafeJson", "{\"mode\":\"preset\",\"preset\":\"javascript:alert(1)\"}"));

        Assert.Equal("Hello", PublishedValues.Text(e, "text"));
        Assert.Null(PublishedValues.Text(e, "empty"));
        Assert.Null(PublishedValues.Text(e, "missing"));
        Assert.Equal("icon-top", PublishedValues.Text(e, "dropdown"));
        Assert.True(PublishedValues.Bool(e, "flag"));
        Assert.True(PublishedValues.Bool(e, "flagText"));
        Assert.Equal(42, PublishedValues.Int(e, "number"));
        Assert.Equal("compact", PublishedValues.Json<SpacingStyleValue>(e, "json")?.Preset);
        Assert.Null(PublishedValues.Json<SpacingStyleValue>(e, "badJson"));
        Assert.Null(PublishedValues.Json<SpacingStyleValue>(e, "unsafeJson"));
        Assert.Null(PublishedValues.Text(null, "anything"));
    }

    // ------------------------------------------------------------------ Appearance

    [Theory]
    [InlineData("split", "split-left")]
    [InlineData("mediaBackground", "background")]
    [InlineData("Split — Text Right", "split-right")]
    [InlineData("background", "background")]
    [InlineData("does-not-exist", "centered")]
    [InlineData(null, "centered")]
    public void Appearance_ResolvesHeroVariantsIncludingLegacyValues(string? stored, string expected)
    {
        (BlockMappingServices services, _) = Services();
        Assert.Equal(expected, services.Appearance.ResolveVariant(HeroComponent.Instance, stored));
    }

    [Fact]
    public void Appearance_KeepsAComponentsOwnSplitStyle_TheLegacyAliasIsOnlyForHero()
    {
        // 0.94: "split" was always rewritten to the Hero's legacy "split-left", so Side by Side fell back to the
        // default style on every component that has its own "split".
        (BlockMappingServices services, _) = Services();
        IComponentDescriptor[] withSplit =
        [
            TeamComponent.Instance, ProcessComponent.Instance, StatisticsComponent.Instance, LogoCloudComponent.Instance,
            IconListComponent.Instance, CountdownComponent.Instance, VideoEmbedComponent.Instance, TestimonialsComponent.Instance,
            TextSectionComponent.Instance,
        ];
        foreach (IComponentDescriptor component in withSplit)
        {
            Assert.Contains(component.SupportedVariants, v => v.Id == "split");
            Assert.Equal("split", services.Appearance.ResolveVariant(component, "split"));
        }
    }

    [Fact]
    public void Appearance_MapsTokensToSafeClassesAndStyles()
    {
        (BlockMappingServices services, FakeMediaResolver media) = Services();
        IPublishedElement settings = Fake.Element("settings",
            ("variant", "bordered"),
            ("background", Json(("mode", "preset"), ("kind", "semantic"), ("colorTokenId", "color.surface.inverse")).ToJsonString()),
            ("spacing", Json(("mode", "preset"), ("preset", "spacious")).ToJsonString()),
            ("alignment", Json(("mode", "preset"), ("containerWidth", "narrow"), ("textAlignment", "center")).ToJsonString()),
            ("responsive", "{\"schemaVersion\":\"" + Pev + "\",\"responsive\":{\"mobile\":{\"visibility\":\"hidden\"}}}"),
            ("anchorId", "#Our Pricing!"));

        BlockAppearance look = services.Appearance.Map(FeatureGridComponent.Instance, settings);

        Assert.Equal("bordered", look.VariantId);
        Assert.Contains("umbfy-pad-spacious", look.Classes);
        Assert.Contains("umbfy-width-narrow", look.Classes);
        Assert.Contains("umbfy-text-center", look.Classes);
        Assert.Contains("umbfy-hide-mobile", look.Classes);
        Assert.Contains("umbfy-on-dark", look.Classes);
        Assert.Contains("background-color:var(--umbfy-color-surface-inverse);", look.InlineStyle);
        Assert.Contains("color:var(--umbfy-color-text-inverse);", look.InlineStyle);
        Assert.Equal("our-pricing", look.AnchorId);
        Assert.False(look.Hidden);
        Assert.Empty(media.ByKey);
    }

    [Theory]
    [InlineData("custom", "#0B1220", true)]
    [InlineData("custom", "#F8FAFC", false)]
    public void Appearance_CustomColourFlipsTextWhenDark(string kind, string color, bool onDark)
    {
        (BlockMappingServices services, _) = Services();
        IPublishedElement settings = Fake.Element("settings",
            ("background", Json(("mode", "custom"), ("kind", kind), ("customColor", color)).ToJsonString()));
        BlockAppearance look = services.Appearance.Map(null, settings);
        Assert.Equal(onDark, look.Classes.Contains("umbfy-on-dark"));
    }

    [Fact]
    public void Appearance_DarkSchemeAndMediaFlipText()
    {
        (BlockMappingServices services, FakeMediaResolver media) = Services();
        Guid key = Guid.NewGuid();
        media.ByKey[key] = "/media/hero.jpg";

        BlockAppearance scheme = services.Appearance.Map(null, Fake.Element("settings",
            ("background", Json(("mode", "preset"), ("kind", "scheme"), ("schemeId", "brand")).ToJsonString())));
        Assert.Contains("umbfy-on-dark", scheme.Classes);
        Assert.Contains("umbfy-scheme--brand", scheme.Classes);

        BlockAppearance image = services.Appearance.Map(null, Fake.Element("settings",
            ("background", Json(("mode", "preset"), ("kind", "media"), ("mediaKey", key.ToString())).ToJsonString())));
        Assert.Contains("umbfy-on-dark", image.Classes);
        Assert.Contains("umbfy-has-bg-image", image.Classes);

        BlockAppearance light = services.Appearance.Map(null, Fake.Element("settings",
            ("background", Json(("mode", "preset"), ("kind", "scheme"), ("schemeId", "surface")).ToJsonString())));
        Assert.DoesNotContain("umbfy-on-dark", light.Classes);
    }

    [Fact]
    public void Appearance_LegacyTextColourIsNoLongerRendered()
    {
        (BlockMappingServices services, _) = Services();
        string legacyText = Json(("mode", "preset"), ("tokenId", "color.text.primary")).ToJsonString();

        BlockAppearance dark = services.Appearance.Map(null, Fake.Element("settings",
            ("background", Json(("mode", "preset"), ("kind", "semantic"), ("colorTokenId", "color.primary")).ToJsonString()),
            ("textToken", legacyText)));
        Assert.Contains("umbfy-on-dark", dark.Classes);
        // The text colour the theme pairs with its primary colour: dark text when that is a light orange or teal.
        Assert.Contains(";color:var(--umbfy-scheme-brand-fg,var(--umbfy-color-text-inverse));", dark.InlineStyle, StringComparison.Ordinal);
        Assert.DoesNotContain("--umbfy-color-text-primary", dark.InlineStyle, StringComparison.Ordinal);

        // 0.78: a stored Text Colour does nothing on light backgrounds either (it made white-on-light text).
        BlockAppearance light = services.Appearance.Map(null, Fake.Element("settings", ("textToken", legacyText)));
        Assert.Null(light.InlineStyle);
    }

    [Fact]
    public void Appearance_RejectsCssInjection()
    {
        (BlockMappingServices services, FakeMediaResolver media) = Services();
        Guid key = Guid.NewGuid();
        media.ByKey[key] = "/media/x.jpg');background:url(javascript:alert(1)";
        IPublishedElement settings = Fake.Element("settings",
            ("background", Json(("mode", "custom"), ("kind", "custom"), ("customColor", "red;background:url(evil)")).ToJsonString()),
            ("textToken", Json(("mode", "preset"), ("tokenId", "color.text;}body{display:none")).ToJsonString()),
            ("backgroundToken", "expression(alert(1))"));

        BlockAppearance look = services.Appearance.Map(null, settings);
        Assert.Null(look.InlineStyle);

        IPublishedElement media1 = Fake.Element("settings",
            ("background", Json(("mode", "preset"), ("kind", "media"), ("mediaKey", key.ToString())).ToJsonString()));
        Assert.Null(services.Appearance.Map(null, media1).InlineStyle);
    }

    [Fact]
    public void Appearance_HideBlockFlagIsRespected()
    {
        (BlockMappingServices services, _) = Services();
        IPublishedElement hero = Fake.Element(ComponentSchemaAliases.HeroContent, ("heading", "Hidden"));
        IPublishedElement settings = Fake.Element(ComponentSchemaAliases.HeroSettings, ("hideBlock", true));
        HeroBlockMapper mapper = new(services, new AppearanceResolver(new DesignTokenValidator()), new FoundationMarkupRenderer());

        Assert.Null(mapper.Map(Block(hero, settings)));
    }

    // ------------------------------------------------------------------ Component mappers

    [Fact]
    public void Hero_MapsLegacyVariantAndDefaultsToH1()
    {
        (BlockMappingServices services, _) = Services();
        IPublishedElement hero = Fake.Element(ComponentSchemaAliases.HeroContent,
            ("heading", "Build faster"),
            ("media", new UmbfyImage("/media/hero.jpg", "Hero")));
        IPublishedElement settings = Fake.Element(ComponentSchemaAliases.HeroSettings, ("variant", "split"));
        HeroBlockMapper mapper = new(services, new AppearanceResolver(new DesignTokenValidator()), new FoundationMarkupRenderer());

        UmbfyBlockView view = Assert.IsType<UmbfyBlockView>(mapper.Map(Block(hero, settings)));
        string html = view.RenderFallback();

        Assert.Equal("split-left", view.VariantId);
        Assert.Contains("<h1 class=\"umbfy-hero__heading\">Build faster</h1>", html);
        Assert.Contains("src=\"/media/hero.jpg\"", html);
        Assert.Contains("umbfy-hero--has-media", html);
    }

    [Fact]
    public void FeatureGrid_RendersItemsAndDropsUnsafeIcons()
    {
        (BlockMappingServices services, _) = Services();
        IPublishedElement grid = Fake.Element(ComponentSchemaAliases.FeatureGridContent,
            ("heading", "Why us"),
            ("columns", 9),
            ("items", new[]
            {
                Fake.Element(ComponentSchemaAliases.FeatureItem, ("title", "Fast"), ("iconKey", "zap")),
                Fake.Element(ComponentSchemaAliases.FeatureItem, ("title", "Odd"), ("iconKey", "\"><script>")),
                Fake.Element(ComponentSchemaAliases.FeatureItem, ("description", "no title — skipped")),
            }));

        string html = Assert.IsType<UmbfyBlockView>(Marketing(services).Map(Block(grid))).RenderFallback();

        Assert.Contains("data-icon=\"zap\"", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("--umbfy-cols:6", html);
        Assert.Equal(2, CountOccurrences(html, "umbfy-feature-grid__item\""));
    }

    [Fact]
    public void Marketing_EmptyBlocksRenderNothing()
    {
        (BlockMappingServices services, _) = Services();
        Assert.Null(Marketing(services).Map(Block(Fake.Element(ComponentSchemaAliases.FaqContent, ("heading", "FAQ")))));
        Assert.Null(Marketing(services).Map(Block(Fake.Element(ComponentSchemaAliases.PricingContent))));
    }

    [Fact]
    public void Tabs_And_Faq_UseUniqueIdsPerBlock()
    {
        (BlockMappingServices services, _) = Services();
        IPublishedElement Tabs() => Fake.Element(ComponentSchemaAliases.TabsContent,
            ("items", new[] { Fake.Element(ComponentSchemaAliases.TabItem, ("label", "A"), ("content", "<p>a</p>")) }));
        MarketingBlockMapper mapper = Marketing(services);

        string first = mapper.Map(Block(Tabs()))!.RenderFallback();
        string second = mapper.Map(Block(Tabs()))!.RenderFallback();
        string firstId = ExtractAttribute(first, "role=\"tab\" id=\"");
        string secondId = ExtractAttribute(second, "role=\"tab\" id=\"");
        Assert.NotEqual(firstId, secondId);

        IPublishedElement faq = Fake.Element(ComponentSchemaAliases.FaqContent,
            ("allowMultipleOpen", false),
            ("items", new[] { Fake.Element(ComponentSchemaAliases.FaqItem, ("question", "Q?"), ("answer", "<p>A <a href=\"javascript:alert(1)\">x</a><script>bad()</script></p>")) }));
        string faqHtml = mapper.Map(Block(faq))!.RenderFallback();
        Assert.Contains("name=\"umbfy-faq-b", faqHtml);
        Assert.DoesNotContain("javascript:", faqHtml);
        Assert.DoesNotContain("<script", faqHtml);
    }

    [Fact]
    public void Pricing_ParsesFeatureLines()
    {
        IPublishedElement plan = Fake.Element(ComponentSchemaAliases.PricingPlan, ("features", "Unlimited pages\n- Phone support\n✓ Hosting\n\n"));
        IReadOnlyList<PricingFeature> features = MarketingBlockMapper.PricingFeatures(plan);

        Assert.Equal(3, features.Count);
        Assert.True(features[0].Included);
        Assert.False(features[1].Included);
        Assert.Equal("Phone support", features[1].Text);
        Assert.Equal("Hosting", features[2].Text);
    }

    [Fact]
    public void Video_RejectsNonAllowListedProvidersAndUnsafeAspectRatio()
    {
        (BlockMappingServices services, _) = Services();
        IPublishedElement video = Fake.Element(ComponentSchemaAliases.VideoEmbedContent,
            ("sourceUrl", "https://evil.example.com/embed"),
            ("aspectRatio", "16/9;background:red"));

        Assert.Null(Marketing(services).Map(Block(video)));
        Assert.Equal("16/9", MarketingMarkupRenderer.SafeAspectRatio("16/9;background:red"));
        Assert.Equal("4/3", MarketingMarkupRenderer.SafeAspectRatio("4:3"));
    }

    [Fact]
    public void Buttons_MapBlockListAndLegacySizes()
    {
        (BlockMappingServices services, _) = Services();
        IPublishedElement button = Fake.Element(ComponentSchemaAliases.Button,
            ("link", new global::Umbraco.Cms.Core.Models.Link { Name = "Contact", Url = "/contact" }),
            ("size", "lg"),
            ("styleVariant", Json(("mode", "preset"), ("variant", "outline")).ToJsonString()));
        IPublishedElement host = Fake.Element("host", ("buttons", new[] { button }));

        UmbfyButtonGroup group = Assert.IsType<UmbfyButtonGroup>(services.ButtonGroup(host));
        UmbfyButton single = Assert.Single(group.Buttons);
        Assert.Equal("large", single.Size);
        Assert.Equal("outline", single.StyleVariant);
        Assert.Equal("/contact", single.Link.Href);
    }

    // ------------------------------------------------------------------ Layout blocks

    [Fact]
    public void TwoColumns_RendersAreasWithRatioAndRejectsUnknownRatio()
    {
        (BlockMappingServices services, _) = Services();
        LayoutBlockMapper mapper = new(services, new SiteBuilderMarkupRenderer());
        IPublishedElement content = Fake.Element(SiteBuilderAliases.TwoColumnsBlock);
        Dictionary<string, string> areas = new() { ["left"] = "<p>L</p>", ["right"] = "<p>R</p>" };

        string html = mapper.Map(Block(content, Fake.Element(SiteBuilderAliases.TwoColumnsSettings, ("ratio", "33-67")), areas))!.RenderFallback();
        Assert.Contains("umbfy-columns--33-67", html);
        Assert.Contains("<p>L</p>", html);
        Assert.Contains("<p>R</p>", html);

        string fallback = mapper.Map(Block(content, Fake.Element(SiteBuilderAliases.TwoColumnsSettings, ("ratio", "10-90\" onload=\"x")), areas))!.RenderFallback();
        Assert.Contains("umbfy-columns--50-50", fallback);
        Assert.DoesNotContain("onload", fallback);
    }

    [Theory]
    [InlineData("50-50", "two-equal")]
    [InlineData("33-67", "thirty-seventy")]
    [InlineData("67-33", "seventy-thirty")]
    [InlineData("25-75", "twenty-five-seventy-five")]
    [InlineData("75-25", "seventy-five-twenty-five")]
    [InlineData("10-90", "two-equal")]
    public void ColumnBlocks_NameTheirColumnsVariant_SoABrowserCanTellTheDesignsApart(string ratio, string variant)
    {
        // #265: the Columns component's designs are stored as the block's ratio. The page names the variant as
        // every other component does, in data-umbfy-variant and the variant class.
        (BlockMappingServices services, _) = Services();
        LayoutBlockMapper mapper = new(services, new SiteBuilderMarkupRenderer());
        Dictionary<string, string> areas = new() { ["left"] = "<p>L</p>", ["right"] = "<p>R</p>", ["first"] = "<p>1</p>", ["content"] = "<p>S</p>" };

        string two = mapper.Map(Block(Fake.Element(SiteBuilderAliases.TwoColumnsBlock), Fake.Element(SiteBuilderAliases.TwoColumnsSettings, ("ratio", ratio)), areas))!.RenderFallback();
        Assert.Contains($"data-umbfy-variant=\"{variant}\"", two);
        Assert.Contains($"umbfy-component--two-columns", two);
        Assert.Contains($"umbfy-component--variant-{variant}", two);

        string three = mapper.Map(Block(Fake.Element(SiteBuilderAliases.ThreeColumnsBlock), null, areas))!.RenderFallback();
        Assert.Contains("data-umbfy-variant=\"three-equal\"", three);
        Assert.Contains("umbfy-component--variant-three-equal", three);

        string section = mapper.Map(Block(Fake.Element(SiteBuilderAliases.SectionBlock), null, areas))!.RenderFallback();
        Assert.Contains("data-umbfy-variant=\"default\"", section);
        Assert.Contains("umbfy-component--variant-default", section);
    }

    [Fact]
    public void ColumnBlocks_MapEveryStoredRatioToARegisteredColumnsVariant()
    {
        Assert.True(Registry().TryGet(StarterKitConstants.ColumnsComponentId, out IComponentDescriptor? columns));
        HashSet<string> registered = columns!.SupportedVariants.Select(v => v.Id).ToHashSet(StringComparer.Ordinal);

        Assert.All(LayoutBlockMapper.RatioVariants.Values.Append(LayoutBlockMapper.ThreeColumnsVariant), id => Assert.Contains(id, registered));
        Assert.Equal(registered.Count, LayoutBlockMapper.RatioVariants.Count + 1);
    }

    [Fact]
    public void EmptyLayoutBlock_IsSkippedLiveButShownInPreview()
    {
        (BlockMappingServices services, _) = Services();
        LayoutBlockMapper mapper = new(services, new SiteBuilderMarkupRenderer());
        IPublishedElement section = Fake.Element(SiteBuilderAliases.SectionBlock);

        Assert.Null(mapper.Map(Block(section)));
        Assert.NotNull(mapper.Map(Block(section, preview: true)));
    }

    [Fact]
    public void ImageBlock_RequiresImageAndValidatesRatio()
    {
        (BlockMappingServices services, _) = Services();
        UtilityBlockMapper mapper = new(services, new SiteBuilderMarkupRenderer());

        Assert.Null(mapper.Map(Block(Fake.Element(SiteBuilderAliases.ImageBlock, ("caption", "No image")))));

        string html = mapper.Map(Block(Fake.Element(SiteBuilderAliases.ImageBlock,
            ("image", new UmbfyImage("/media/a.jpg", "A", 800, 600)),
            ("aspectRatio", "16:9"),
            ("caption", "Caption"))))!.RenderFallback();
        Assert.Contains("umbfy-ratio-16-9", html);
        Assert.Contains("width=\"800\" height=\"600\"", html);
        Assert.Contains("<figcaption", html);
    }

    // ------------------------------------------------------------------ Schema

    [Fact]
    public void BlockGridLayout_GroupsBlocksAndKeepsCustomBlocks()
    {
        Guid custom = Guid.NewGuid();
        Dictionary<string, object> existing = new()
        {
            ["blocks"] = new JsonArray(
                new JsonObject { ["contentElementTypeKey"] = custom.ToString(), ["label"] = "Agency block" },
                new JsonObject { ["contentElementTypeKey"] = ComponentSchemaAliases.HeroContentKey.ToString(), ["label"] = "stale" }),
        };

        IDictionary<string, object> config = BlockGridLayout.BuildConfiguration(existing);
        JsonArray blocks = (JsonArray)config["blocks"];

        Assert.Contains(blocks, b => b!["contentElementTypeKey"]!.GetValue<string>() == custom.ToString());
        JsonNode hero = Assert.Single(blocks, b => b!["contentElementTypeKey"]!.GetValue<string>() == ComponentSchemaAliases.HeroContentKey.ToString())!;
        Assert.Equal("Hero: " + HeadingValue.LabelExpression, hero["label"]!.GetValue<string>());
        Assert.Equal(7, ((JsonArray)config["blockGroups"]).Count);

        // Columns accept content blocks only — never layout blocks or heroes.
        Assert.DoesNotContain(SiteBuilderAliases.TwoColumnsBlockKey, BlockGridLayout.ColumnContentKeys);
        Assert.DoesNotContain(SiteBuilderAliases.SectionBlockKey, BlockGridLayout.ColumnContentKeys);
        Assert.DoesNotContain(ComponentSchemaAliases.HeroContentKey, BlockGridLayout.ColumnContentKeys);
        Assert.Contains(ComponentSchemaAliases.TextSectionContentKey, BlockGridLayout.ColumnContentKeys);

        Assert.True(BlockGridLayout.IsEquivalent(config, BlockGridLayout.BuildConfiguration(config)));
        Assert.False(BlockGridLayout.IsEquivalent(existing, config));
    }

    [Fact]
    public void SchemaInstaller_CoversEveryComponentWithSettings()
    {
        ComponentRegistry registry = Registry();
        registry.Register(InqivoFormComponent.Instance);
        foreach ((string componentId, Guid settingsKey) in StarterKitComponentSchemaInstaller.ComponentSettings)
        {
            Assert.True(registry.TryGet(componentId, out IComponentDescriptor? component), componentId);
            Assert.NotEqual(Guid.Empty, settingsKey);
            Assert.NotEmpty(component!.SupportedVariants);
        }

        Guid[] variantKeys = StarterKitComponentSchemaInstaller.ComponentSettings
            .Select(c => SiteBuilderAliases.VariantDataTypeKey(c.ComponentId))
            .ToArray();
        Assert.Equal(variantKeys.Length, variantKeys.Distinct().Count());
        Assert.Equal(variantKeys[0], SiteBuilderAliases.VariantDataTypeKey(StarterKitComponentSchemaInstaller.ComponentSettings[0].ComponentId));
    }

    [Fact]
    public void Options_ProvisionByDefaultWithoutDemoTypes()
    {
        StarterKitOptions options = new();
        Assert.True(options.AutoInstallComponentSchema);
        Assert.False(options.InstallDemoDocumentTypes);
        Assert.DoesNotContain("demo", Composers.StarterKitSchemaStartupHandler.CurrentStamp(options), StringComparison.Ordinal);
        Assert.EndsWith("|demo", Composers.StarterKitSchemaStartupHandler.CurrentStamp(new StarterKitOptions { InstallDemoDocumentTypes = true }), StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ CSS / markup safety

    [Fact]
    public void CssOptimizer_PreservesWhitespaceInsideMathFunctions()
    {
        string minified = new CssOptimizer().Minify(
            ":root {\n  --size: clamp(1.5rem, 2.5vw + 1rem, 3rem);\n  --gap: calc(100% - 2rem);\n}\na + b { color: red; }");

        Assert.Contains("clamp(1.5rem,2.5vw + 1rem,3rem)", minified);
        Assert.Contains("calc(100% - 2rem)", minified);
        Assert.Contains("a+b{color:red;}", minified);
    }

    [Fact]
    public void RichText_StripsScriptsHandlersAndScriptUrls()
    {
        string clean = RichText.Sanitize(
            "<p onclick=\"x()\">Hi</p><script>alert(1)</script><style>p{}</style><a href='javascript:alert(1)'>a</a><img src=\"data:text/html,x\"><iframe src=\"//x\"></iframe>");

        Assert.Equal("<p>Hi</p><a href=\"#\">a</a><img src=\"#\">", clean);
    }

    // ------------------------------------------------------------------ Generated client catalogue

    /// <summary>
    /// The backoffice Variant Picker shows names/descriptions from a generated TypeScript file.
    /// Regenerate after changing component variants: set UMBFY_UPDATE_GENERATED=1 and run this test.
    /// </summary>
    [Fact]
    public void VariantCatalog_ClientFileIsInSyncWithRegistry()
    {
        string expected = BuildVariantCatalog(Registry());
        string path = Path.Combine(PackageRoot(), "Client", "src", "shared", "variants.generated.ts");
        if (Environment.GetEnvironmentVariable("UMBFY_UPDATE_GENERATED") == "1")
        {
            File.WriteAllText(path, expected);
        }

        Assert.True(File.Exists(path), "Missing " + path);
        Assert.Equal(expected, File.ReadAllText(path).Replace("\r\n", "\n"));
    }

    // ------------------------------------------------------------------ Binary compatibility

    /// <summary>
    /// The package compiles against the lowest supported Umbraco (17.0) but must run on 18.x. Umbraco 18
    /// moved members (e.g. IPublishedContent.Name/Id) to base interfaces, which breaks callers compiled
    /// against 17 at runtime. This test loads every Umbraco member the package references and verifies it
    /// exists in the Umbraco version the test host runs on.
    /// </summary>
    [Fact]
    public void Package_OnlyReferencesUmbracoMembersThatExistAtRuntime()
    {
        Assembly package = typeof(StarterKitConstants).Assembly;
        using FileStream stream = File.OpenRead(package.Location);
        using PEReader pe = new(stream);
        MetadataReader md = pe.GetMetadataReader();
        List<string> missing = [];
        int checkedCount = 0;

        foreach (MemberReferenceHandle handle in md.MemberReferences)
        {
            MemberReference member = md.GetMemberReference(handle);
            if (member.Parent.Kind != HandleKind.TypeReference)
            {
                continue;
            }

            TypeReference typeRef = md.GetTypeReference((TypeReferenceHandle)member.Parent);
            string? assemblyName = ResolutionAssembly(md, typeRef);
            if (assemblyName is null || !assemblyName.StartsWith("Umbraco", StringComparison.Ordinal))
            {
                continue;
            }

            string typeName = TypeName(md, typeRef);
            string name = md.GetString(member.Name);
            Assembly? umbraco;
            try
            {
                umbraco = Assembly.Load(assemblyName);
            }
            catch (FileNotFoundException)
            {
                // Compile-only references (e.g. Management API) are not deployed to the test runner.
                continue;
            }

            Type? type = umbraco.GetType(typeName, throwOnError: false);
            if (type is null)
            {
                missing.Add("type " + typeName);
                continue;
            }

            checkedCount++;
            if (member.GetKind() == MemberReferenceKind.Field)
            {
                if (type.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance) is null)
                {
                    missing.Add("field " + typeName + "." + name);
                }

                continue;
            }

            // Parameter types matter: GetById(Guid) must not be satisfied by GetById(int).
            MethodSignature<string> signature = member.DecodeMethodSignature(new SignatureTypeNames(), null);
            bool found = AllMethods(type)
                .Where(m => name == ".ctor" ? m is ConstructorInfo : m.Name == name)
                .Any(m => ParametersMatch(m.GetParameters(), signature.ParameterTypes));
            if (!found)
            {
                missing.Add("method " + typeName + "::" + name + "(" + string.Join(", ", signature.ParameterTypes) + ")");
            }
        }

        Assert.True(checkedCount > 50, "Expected to check Umbraco member references, found " + checkedCount);
        Assert.True(missing.Count == 0, "Umbraco members missing at runtime:\n" + string.Join("\n", missing));
    }

    private static IEnumerable<MethodBase> AllMethods(Type type)
    {
        // IL binds to the exact declaring type: a call compiled as IPublishedContent::get_Name fails on 18 even
        // though IPublishedElement::get_Name exists. So interfaces are NOT searched through their parents.
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        return type.GetMethods(flags).Cast<MethodBase>().Concat(type.GetConstructors(flags));
    }

    private static string? ResolutionAssembly(MetadataReader md, TypeReference typeRef) => typeRef.ResolutionScope.Kind switch
    {
        HandleKind.AssemblyReference => md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)typeRef.ResolutionScope).Name),
        HandleKind.TypeReference => ResolutionAssembly(md, md.GetTypeReference((TypeReferenceHandle)typeRef.ResolutionScope)),
        _ => null,
    };

    private static string TypeName(MetadataReader md, TypeReference typeRef)
    {
        if (typeRef.ResolutionScope.Kind == HandleKind.TypeReference)
        {
            return TypeName(md, md.GetTypeReference((TypeReferenceHandle)typeRef.ResolutionScope)) + "+" + md.GetString(typeRef.Name);
        }

        string ns = md.GetString(typeRef.Namespace);
        return (ns.Length > 0 ? ns + "." : string.Empty) + md.GetString(typeRef.Name);
    }

    private static bool ParametersMatch(ParameterInfo[] actual, System.Collections.Immutable.ImmutableArray<string> expected) =>
        actual.Length == expected.Length &&
        actual.Zip(expected).All(pair => pair.Second == "*" || pair.Second == RuntimeTypeName(pair.First.ParameterType));

    private static string RuntimeTypeName(Type type)
    {
        if (type.IsGenericParameter || type.ContainsGenericParameters && !type.IsGenericType)
        {
            return "*";
        }

        if (type.IsByRef)
        {
            return RuntimeTypeName(type.GetElementType()!) + "&";
        }

        if (type.IsArray)
        {
            return RuntimeTypeName(type.GetElementType()!) + "[]";
        }

        Type definition = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        return (definition.Namespace is { Length: > 0 } ns ? ns + "." : string.Empty) +
               (definition.IsNested ? NestedName(definition) : definition.Name);
    }

    private static string NestedName(Type type) =>
        type.DeclaringType is { } parent ? NestedName(parent) + "+" + type.Name : type.Name;

    /// <summary>Decodes a member reference signature to comparable type names ("*" for generic parameters).</summary>
    private sealed class SignatureTypeNames : ISignatureTypeProvider<string, object?>
    {
        public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[]";
        public string GetByReferenceType(string elementType) => elementType + "&";
        public string GetFunctionPointerType(MethodSignature<string> signature) => "*";
        public string GetGenericInstantiation(string genericType, System.Collections.Immutable.ImmutableArray<string> typeArguments) => genericType;
        public string GetGenericMethodParameter(object? genericContext, int index) => "*";
        public string GetGenericTypeParameter(object? genericContext, int index) => "*";
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
        public string GetPinnedType(string elementType) => elementType;
        public string GetPointerType(string elementType) => "*";
        public string GetSZArrayType(string elementType) => elementType == "*" ? "*" : elementType + "[]";

        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode switch
        {
            PrimitiveTypeCode.Boolean => "System.Boolean",
            PrimitiveTypeCode.Byte => "System.Byte",
            PrimitiveTypeCode.SByte => "System.SByte",
            PrimitiveTypeCode.Char => "System.Char",
            PrimitiveTypeCode.Int16 => "System.Int16",
            PrimitiveTypeCode.UInt16 => "System.UInt16",
            PrimitiveTypeCode.Int32 => "System.Int32",
            PrimitiveTypeCode.UInt32 => "System.UInt32",
            PrimitiveTypeCode.Int64 => "System.Int64",
            PrimitiveTypeCode.UInt64 => "System.UInt64",
            PrimitiveTypeCode.Single => "System.Single",
            PrimitiveTypeCode.Double => "System.Double",
            PrimitiveTypeCode.String => "System.String",
            PrimitiveTypeCode.Object => "System.Object",
            PrimitiveTypeCode.IntPtr => "System.IntPtr",
            PrimitiveTypeCode.UIntPtr => "System.UIntPtr",
            PrimitiveTypeCode.Void => "System.Void",
            _ => "*",
        };

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
        {
            TypeDefinition definition = reader.GetTypeDefinition(handle);
            string ns = reader.GetString(definition.Namespace);
            return (ns.Length > 0 ? ns + "." : string.Empty) + reader.GetString(definition.Name);
        }

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) =>
            TypeName(reader, reader.GetTypeReference(handle));

        public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
            reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);
    }

    // ------------------------------------------------------------------ helpers

    internal static string BuildVariantCatalog(IComponentRegistry registry)
    {
        Dictionary<string, List<ComponentVariant>> byId = new(StringComparer.Ordinal);
        foreach (IComponentDescriptor component in registry.GetAll().OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            foreach (ComponentVariant variant in component.SupportedVariants)
            {
                if (!byId.TryGetValue(variant.Id, out List<ComponentVariant>? list))
                {
                    byId[variant.Id] = list = [];
                }

                list.Add(variant);
            }
        }

        StringBuilder sb = new();
        sb.Append("// Generated from the C# component registry by SiteBuilderTests.VariantCatalog_ClientFileIsInSyncWithRegistry.\n");
        sb.Append("// Regenerate: UMBFY_UPDATE_GENERATED=1 dotnet test --filter VariantCatalog\n");
        sb.Append("export const UMBFY_VARIANTS: Readonly<Record<string, { name: string; description: string }>> = {\n");
        foreach ((string id, List<ComponentVariant> variants) in byId.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            // Ids shared by several components with different wording get a neutral, humanised label.
            bool consistent = variants.Select(v => v.Name + "|" + v.Description).Distinct().Count() == 1;
            string name = consistent ? variants[0].Name : Humanize(id);
            string description = consistent ? variants[0].Description : string.Empty;
            sb.Append("  ").Append(System.Text.Json.JsonSerializer.Serialize(id))
                .Append(": { name: ").Append(System.Text.Json.JsonSerializer.Serialize(name))
                .Append(", description: ").Append(System.Text.Json.JsonSerializer.Serialize(description))
                .Append(" },\n");
        }

        sb.Append("};\n\n");

        // Per component: a style picker matches its data type's items to one component, so shared ids such as
        // "compact" get that component's own wording.
        sb.Append("export const UMBFY_COMPONENT_VARIANTS: Readonly<Record<string, readonly { id: string; name: string; description: string }[]>> = {\n");
        foreach (IComponentDescriptor component in registry.GetAll().OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            sb.Append("  ").Append(System.Text.Json.JsonSerializer.Serialize(component.Id)).Append(": [\n");
            foreach (ComponentVariant variant in component.SupportedVariants)
            {
                sb.Append("    { id: ").Append(System.Text.Json.JsonSerializer.Serialize(variant.Id))
                    .Append(", name: ").Append(System.Text.Json.JsonSerializer.Serialize(variant.Name))
                    .Append(", description: ").Append(System.Text.Json.JsonSerializer.Serialize(variant.Description))
                    .Append(" },\n");
            }

            sb.Append("  ],\n");
        }

        sb.Append("};\n");
        return sb.ToString();
    }

    private static string Humanize(string id)
    {
        string spaced = id.Replace('-', ' ').Replace('_', ' ');
        return char.ToUpperInvariant(spaced[0]) + spaced[1..];
    }

    /// <summary>
    /// Walks up from the test output folder (CI builds map source paths to "/_/", so
    /// [CallerFilePath] cannot be used to find files on disk).
    /// </summary>
    private static string PackageRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "UMBFY.Umbraco.StarterKit");
            if (Directory.Exists(Path.Combine(candidate, "Client")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("Could not locate UMBFY.Umbraco.StarterKit from " + AppContext.BaseDirectory);
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static string ExtractAttribute(string html, string prefix)
    {
        int start = html.IndexOf(prefix, StringComparison.Ordinal) + prefix.Length;
        return html[start..html.IndexOf('"', start)];
    }
}
