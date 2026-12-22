using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Assets;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Models;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Tracking;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class ComponentFrameworkTests
{
    private static (ThemeRegistry Registry, ThemeInheritanceResolver Inheritance) CreateThemeStack()
    {
        DesignTokenValidator tokenValidator = new();
        ThemeConfigurationValidator validator = new(tokenValidator);
        ThemeRegistry registry = new(validator);
        registry.Register(NeutralTestTheme.Create());
        ThemeInheritanceResolver inheritance = new(registry, validator);
        return (registry, inheritance);
    }

    private static EffectiveTheme NeutralEffective()
    {
        (_, ThemeInheritanceResolver inheritance) = CreateThemeStack();
        return inheritance.ResolveEffective(StarterKitConstants.DefaultThemeId);
    }

    [Fact]
    public void Catalog_ListsCategoriesAndFiltersTextSection()
    {
        ComponentRegistry registry = new();
        registry.Register(TextSectionComponent.Instance);
        ComponentCatalog catalog = new(registry);

        Assert.Equal(9, catalog.Categories.Count);
        Assert.Single(catalog.GetByCategory(ComponentCategory.ContentAndText.Id));
        Assert.Empty(catalog.GetByCategory(ComponentCategory.HeroesAndIntroductions.Id));
        Assert.Contains(catalog.Search("intro"), c => c.Id == StarterKitConstants.TextSectionComponentId);
        Assert.Contains(
            catalog.FilterByCapability(ComponentCapability.SupportsButtonGroup),
            c => c.Id == StarterKitConstants.TextSectionComponentId);
    }

    [Fact]
    public void VariantResolver_ValidatesAndFallsBack()
    {
        ComponentVariantResolver resolver = new();
        TextSectionComponent component = TextSectionComponent.Instance;

        Assert.Equal("centered", resolver.Resolve(component, "centered").Id);
        Assert.Equal("default", resolver.Resolve(component, "unknown-variant").Id);
        Assert.Equal("default", resolver.Resolve(component, null).Id);
        Assert.Equal(
            "~/Views/Partials/Umbfy/Components/TextSection/Centered.cshtml",
            resolver.ResolveViewName(component, resolver.Resolve(component, "centered")));
        Assert.Equal(
            "~/Views/Partials/Umbfy/Components/TextSection/Default.cshtml",
            resolver.ResolveViewName(component, resolver.Resolve(component, "default")));
    }

    [Fact]
    public void LinkResolver_RejectsUnsafeSchemes_AndResolvesSafeLinks()
    {
        UmbfyLinkResolver resolver = new();

        UmbfyLink js = resolver.Resolve(new UmbfyLinkInput("Click", Url: "javascript:alert(1)"));
        Assert.False(js.CanRender);
        Assert.Contains("Unsafe", js.FailureReason, StringComparison.OrdinalIgnoreCase);

        UmbfyLink data = resolver.Resolve(new UmbfyLinkInput("Click", Url: "data:text/html,hi"));
        Assert.False(data.CanRender);

        UmbfyLink external = resolver.Resolve(new UmbfyLinkInput(
            "Docs",
            Url: "https://example.com/docs",
            Target: "_blank"));
        Assert.True(external.CanRender);
        Assert.Equal("_blank", external.Target);
        Assert.Equal("noopener noreferrer", external.Rel);

        UmbfyLink internalLink = resolver.Resolve(new UmbfyLinkInput(
            "Home",
            ContentKey: Guid.Parse("11111111-1111-1111-1111-111111111111")));
        Assert.True(internalLink.CanRender);
        Assert.Equal(UmbfyLinkKind.Internal, internalLink.Kind);

        UmbfyLink empty = resolver.Resolve(new UmbfyLinkInput("Missing"));
        Assert.False(empty.CanRender);
    }

    [Fact]
    public void ButtonGroup_SerializesMultipleStyledButtons_AndDropsUnresolved()
    {
        ButtonGroupResolver resolver = new(new UmbfyLinkResolver(), new PropertyEditorValueValidator());
        UmbfyButtonInput[] inputs =
        [
            new(
                new UmbfyLinkInput("Get Started", Url: "https://example.com/start"),
                ButtonStyleValue.Primary(),
                ColorTokenId: "color.primary",
                Size: "medium"),
            new(
                new UmbfyLinkInput("Learn More", Url: "https://example.com/more"),
                new ButtonStyleValue(
                    SchemaVersion: StarterKitSchemaVersions.PropertyEditorValue,
                    Mode: StyleValueMode.Preset,
                    Variant: ButtonStylePreset.VariantOutline,
                    Size: ButtonStylePreset.SizeMedium),
                ColorTokenId: "color.secondary",
                Size: "medium"),
            new(new UmbfyLinkInput("Bad", Url: "javascript:void(0)")),
        ];

        UmbfyButtonGroup group = resolver.Resolve(inputs);
        Assert.Equal(2, group.Buttons.Count);
        Assert.Equal("primary", group.Buttons[0].StyleVariant);
        Assert.Equal("outline", group.Buttons[1].StyleVariant);

        string json = ButtonGroupJson.Serialize(inputs);
        IReadOnlyList<UmbfyButtonInput> roundTrip = ButtonGroupJson.Deserialize(json);
        Assert.Equal(3, roundTrip.Count);
    }

    [Fact]
    public void TrackingMetadata_FiltersSensitiveParameters_WithoutDispatch()
    {
        ComponentTrackingMetadata disabled = ComponentTrackingMetadata.FromValue(null);
        Assert.False(disabled.Enabled);

        ComponentTrackingMetadata meta = ComponentTrackingMetadata.FromValue(new TrackingSettingsValue(
            SchemaVersion: StarterKitSchemaVersions.PropertyEditorValue,
            Enabled: true,
            EventPresetId: "preset.click",
            EventName: "button_click",
            EventParameters: new Dictionary<string, string>
            {
                ["label"] = "cta",
                ["user_email"] = "secret@example.com",
                ["password"] = "nope",
            },
            ConsentCategory: "analytics",
            TrackingPlacement: "text-section",
            InteractionId: "int-1"));

        Assert.True(meta.Enabled);
        Assert.Equal("button_click", meta.EventName);
        Assert.Contains("label", meta.EventParameters.Keys);
        Assert.DoesNotContain("user_email", meta.EventParameters.Keys);
        Assert.DoesNotContain("password", meta.EventParameters.Keys);
    }

    [Fact]
    public void ContentMapper_EncodesUnsafeHtml_AndMapsSettings()
    {
        TextSectionContentMapper mapper = new(
            new ButtonGroupResolver(new UmbfyLinkResolver(), new PropertyEditorValueValidator()));

        TextSectionContent content = mapper.MapContent(
            "<script>x</script>",
            "<p>Hello</p>",
            "Intro",
            null);
        Assert.DoesNotContain("<script>", content.Heading, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("<p>Hello</p>", content.BodyHtml);

        TextSectionContent dirty = mapper.MapContent(
            "Safe",
            "<script>alert(1)</script>",
            null,
            null);
        Assert.DoesNotContain("<script>", dirty.BodyHtml, StringComparison.OrdinalIgnoreCase);

        TextSectionSettings settings = mapper.MapSettings("centered", null);
        Assert.Equal("centered", settings.VariantId);
    }

    [Fact]
    public async Task AssetDependencies_AreDeduplicated()
    {
        ComponentAssetDependencyResolver resolver = new();
        ComponentAssetSet set = await resolver.ResolveAsync(
            "site-default",
            [TextSectionComponent.Instance, TextSectionComponent.Instance]);

        Assert.Equal(2, set.DependencyKeys.Count);
        Assert.Contains("theme-css", set.DependencyKeys);
        Assert.Contains("component:text-section", set.DependencyKeys);
    }

    // ---------------------------------------------------------------- #435/#436: intro switch and outro

    private static TextSectionRenderModel TextSection(
        string variantId = "default",
        bool showIntro = true,
        OutroValue? outro = null)
    {
        EffectiveTheme theme = NeutralEffective();
        ComponentVariant variant = new(variantId, variantId, string.Empty);
        TextSectionContentMapper mapper = new(new ButtonGroupResolver(new UmbfyLinkResolver(), new PropertyEditorValueValidator()));
        TextSectionContent content = mapper.MapContent("About us", "<p>Body</p>", "Intro", []);
        TextSectionSettings settings = mapper.MapSettings(variant.Id, null);
        ResolvedAppearance appearance = new AppearanceResolver(new DesignTokenValidator())
            .Resolve(theme.Tokens, component: TextSectionComponent.Instance.DefaultAppearance);

        return new TextSectionRenderModel(
            content,
            settings,
            variant,
            theme,
            appearance,
            theme.ThemeId,
            "umbfy-block umbfy-component--text-section",
            InlineStyle: string.Empty,
            ShowIntro: showIntro,
            Outro: outro);
    }

    [Fact]
    public void TextSection_ShowsItsIntroByDefault()
    {
        string html = new TextSectionMarkupRenderer().Render(TextSection());

        Assert.Contains("About us", html, StringComparison.Ordinal);
        Assert.Contains("Intro", html, StringComparison.Ordinal);
        Assert.Contains("<p>Body</p>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void TextSection_WithTheIntroOff_KeepsTheBodyAndWritesNoHeading()
    {
        string html = new TextSectionMarkupRenderer().Render(TextSection(showIntro: false));

        Assert.DoesNotContain("About us", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-text-section__heading", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-text-section__intro", html, StringComparison.Ordinal);
        Assert.Contains("<p>Body</p>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void TextSection_WithTheIntroOff_LeavesNoEmptyHeadingColumn()
    {
        string html = new TextSectionMarkupRenderer().Render(TextSection("split", showIntro: false));

        Assert.DoesNotContain("umbfy-text-section__head\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-text-section__split", html, StringComparison.Ordinal);
        Assert.Contains("<p>Body</p>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void TextSection_WithoutAnOutro_RendersAsBefore() =>
        Assert.DoesNotContain(
            "umbfy-section-outro",
            new TextSectionMarkupRenderer().Render(TextSection()),
            StringComparison.Ordinal);

    [Fact]
    public void TextSection_OutroClosesTheBlock_AfterTheBody()
    {
        OutroValue outro = new(
            Show: true,
            new HeadingValue("Still deciding?", "h3"),
            "<p>Talk to us.</p>");

        string html = new TextSectionMarkupRenderer().Render(TextSection(outro: outro));

        Assert.Contains("<footer class=\"umbfy-section-outro\">", html, StringComparison.Ordinal);
        Assert.Contains("<h3 class=\"umbfy-section-outro__heading\">Still deciding?</h3>", html, StringComparison.Ordinal);
        Assert.Contains("<p>Talk to us.</p>", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf("<p>Body</p>", StringComparison.Ordinal) < html.IndexOf("umbfy-section-outro", StringComparison.Ordinal));
        Assert.EndsWith("</div></section>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void TextSection_AnOutroThatIsOff_WritesNothing()
    {
        OutroValue outro = new(Show: false, new HeadingValue("Still deciding?", "h3"), "<p>Talk to us.</p>");

        Assert.DoesNotContain(
            "umbfy-section-outro",
            new TextSectionMarkupRenderer().Render(TextSection(outro: outro)),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("split", true)]
    [InlineData("Heading Beside", true)]
    [InlineData("default", false)]
    [InlineData("narrow", false)]
    [InlineData("columns", false)]
    [InlineData("highlight", false)]
    public void TextSectionMarkup_HeadingBeside_WrapsHeadingAndText_OtherStylesDoNot(string variantId, bool beside)
    {
        EffectiveTheme theme = NeutralEffective();
        ComponentVariant variant = new(variantId, variantId, string.Empty);
        TextSectionContentMapper mapper = new(new ButtonGroupResolver(new UmbfyLinkResolver(), new PropertyEditorValueValidator()));
        TextSectionContent content = mapper.MapContent("About us", "<p>Body</p>", "Intro",
            [new UmbfyButtonInput(new UmbfyLinkInput("More", Url: "/about/"), ButtonStyleValue.Primary())]);
        TextSectionSettings settings = mapper.MapSettings(variant.Id, null);
        ResolvedAppearance appearance = new AppearanceResolver(new DesignTokenValidator()).Resolve(theme.Tokens, component: TextSectionComponent.Instance.DefaultAppearance);
        TextSectionRenderModel model = new(content, settings, variant, theme, appearance, theme.ThemeId, "umbfy-block umbfy-component--text-section", InlineStyle: string.Empty);

        string html = new TextSectionMarkupRenderer().Render(model);
        if (beside)
        {
            Assert.Contains("<div class=\"umbfy-text-section__split\"><div class=\"umbfy-text-section__head\">", html, StringComparison.Ordinal);
            // Heading and intro in the head column; body and buttons in the main column.
            Assert.True(html.IndexOf("About us", StringComparison.Ordinal) < html.IndexOf("umbfy-text-section__main", StringComparison.Ordinal));
            Assert.True(html.IndexOf("umbfy-text-section__main", StringComparison.Ordinal) < html.IndexOf("<p>Body</p>", StringComparison.Ordinal));
            Assert.True(html.IndexOf("<p>Body</p>", StringComparison.Ordinal) < html.IndexOf("href=\"/about/\"", StringComparison.Ordinal));
            Assert.EndsWith("</div></div></div></section>", html, StringComparison.Ordinal);
        }
        else
        {
            Assert.DoesNotContain("umbfy-text-section__split", html, StringComparison.Ordinal);
        }

        // Highlight Box: one panel inside the container (so the container keeps its gutters).
        Assert.Equal(variantId == "highlight", html.Contains("<div class=\"umbfy-text-section__box\">", StringComparison.Ordinal));
    }

    [Fact]
    public void TextSectionMarkup_RendersVariantHeadingAndSafeButtons()
    {
        EffectiveTheme theme = NeutralEffective();
        ComponentVariant variant = new ComponentVariantResolver().Resolve(TextSectionComponent.Instance, "centered");
        TextSectionContentMapper mapper = new(new ButtonGroupResolver(new UmbfyLinkResolver(), new PropertyEditorValueValidator()));
        TextSectionContent content = mapper.MapContent(
            "Welcome",
            "Body copy",
            "Intro",
            [
                new UmbfyButtonInput(
                    new UmbfyLinkInput("Go", Url: "https://example.com", Target: "_blank"),
                    ButtonStyleValue.Primary()),
            ]);
        TextSectionSettings settings = mapper.MapSettings(variant.Id, null);
        ResolvedAppearance appearance = new AppearanceResolver(new DesignTokenValidator()).Resolve(
            theme.Tokens,
            component: TextSectionComponent.Instance.DefaultAppearance with { Alignment = "center" },
            section: settings.Appearance);
        TextSectionRenderModel model = new(
            Content: content,
            Settings: settings,
            Variant: variant,
            Theme: theme,
            Appearance: appearance,
            ThemeScopeAttribute: theme.ThemeId,
            CssClasses: "umbfy-component umbfy-component--text-section umbfy-component--variant-centered");

        string html = new TextSectionMarkupRenderer().Render(model);
        Assert.Contains("umbfy-component--text-section", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-variant=\"centered\"", html, StringComparison.Ordinal);
        Assert.Contains(">Welcome<", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-btn--primary", html, StringComparison.Ordinal);
        Assert.Contains("rel=\"noopener noreferrer\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SchemaAliases_AreStableAndVersioned()
    {
        Assert.Equal("umbfyTextSection", ComponentSchemaAliases.TextSectionContent);
        Assert.Equal("umbfyTextSectionSettings", ComponentSchemaAliases.TextSectionSettings);
        Assert.Equal("umbfyButton", ComponentSchemaAliases.Button);
        Assert.Equal("starter-kit-component-schema-v37", ComponentSchemaAliases.SchemaInstallerVersion);
        Assert.NotEqual(Guid.Empty, ComponentSchemaAliases.TextSectionContentKey);
        Assert.Equal(
            StarterKitSchemaVersions.ComponentSchemaInstaller,
            "umbfy.starterkit.component-schema/4");
    }

    [Fact]
    public void Appearance_InheritsThemeThenSectionOverride()
    {
        EffectiveTheme theme = NeutralEffective();
        AppearanceResolver appearance = new(new DesignTokenValidator());
        ComponentAppearanceSettings section = ComponentAppearanceSettings.TextSectionDefaults with
        {
            Alignment = "center",
            BackgroundTokenId = "color.surface",
        };

        ResolvedAppearance resolved = appearance.Resolve(
            theme.Tokens,
            component: ComponentAppearanceSettings.TextSectionDefaults,
            section: section);

        Assert.Equal("center", resolved.Alignment);
        Assert.False(string.IsNullOrWhiteSpace(resolved.ResolvedBackgroundCss));
        Assert.False(string.IsNullOrWhiteSpace(resolved.ResolvedTextCss));
    }

    [Fact]
    public void RenderingDiagnostics_RecordLatencyAndHtmlHint()
    {
        ComponentRenderingDiagnostics diagnostics = new();
        diagnostics.RecordRender(TimeSpan.FromMilliseconds(12), success: true, htmlHintBytes: 512);
        ComponentRenderingDiagnosticsSnapshot snap = diagnostics.Snapshot();
        Assert.Equal(1, snap.Renders);
        Assert.Equal(0, snap.Failures);
        Assert.Equal(12, snap.LastRenderMilliseconds);
        Assert.Equal(512, snap.LastHtmlHintBytes);
    }
}
