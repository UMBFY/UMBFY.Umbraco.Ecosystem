using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Assets;
using UMBFY.Umbraco.StarterKit.Components.BlockGrid;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Models;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Tracking;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.PageBuilder;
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

    private static IComponentRenderer CreateRenderer(EffectiveTheme? theme = null)
    {
        EffectiveTheme effective = theme ?? NeutralEffective();
        ComponentRegistry registry = new();
        registry.Register(TextSectionComponent.Instance);
        StubThemeManagement themes = new(effective);
        StubThemeAssets assets = new();
        return new ComponentRenderer(
            registry,
            new ComponentVariantResolver(),
            new TextSectionContentMapper(new ButtonGroupResolver(new UmbfyLinkResolver(), new PropertyEditorValueValidator())),
            themes,
            new AppearanceResolver(new DesignTokenValidator()),
            new ComponentAssetDependencyResolver(assets),
            NullLogger<ComponentRenderer>.Instance,
            new ComponentRenderingDiagnostics());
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
        StubThemeAssets assets = new();
        ComponentAssetDependencyResolver resolver = new(assets);
        ComponentAssetSet set = await resolver.ResolveAsync(
            "site-default",
            [TextSectionComponent.Instance, TextSectionComponent.Instance]);

        Assert.Equal(2, set.DependencyKeys.Count);
        Assert.Contains("theme-css", set.DependencyKeys);
        Assert.Contains("component:text-section", set.DependencyKeys);
        Assert.Single(set.PublicUrls);
        Assert.NotNull(set.ThemeStylesheet);
    }

    [Fact]
    public async Task Renderer_BuildsTypedContext_WithThemeAndMarkup()
    {
        IComponentRenderer renderer = CreateRenderer();
        ComponentRenderContext context = await renderer.BuildTextSectionAsync(new TextSectionRenderRequest(
            SiteScopeId: "site-default",
            Heading: "Welcome",
            Body: "Body copy",
            Introduction: "Intro",
            Buttons:
            [
                new UmbfyButtonInput(
                    new UmbfyLinkInput("Go", Url: "https://example.com", Target: "_blank"),
                    ButtonStyleValue.Primary()),
            ],
            VariantId: "centered",
            SectionAppearance: null));

        Assert.True(context.IsSuccess);
        Assert.Equal("centered", context.Variant.Id);
        Assert.Contains("Centered.cshtml", context.ViewPath, StringComparison.Ordinal);
        Assert.Contains("theme-css", context.AssetDependencies);
        Assert.NotNull(context.Stylesheet);
        Assert.NotNull(context.Appearance);

        TextSectionRenderModel model = Assert.IsType<TextSectionRenderModel>(context.Content);
        string html = new TextSectionMarkupRenderer().Render(model);
        Assert.Contains("umbfy-component--text-section", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-variant=\"centered\"", html, StringComparison.Ordinal);
        Assert.Contains(">Welcome<", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-btn--primary", html, StringComparison.Ordinal);
        Assert.Contains("rel=\"noopener noreferrer\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Renderer_FailsSafely_ForUnknownComponent()
    {
        EffectiveTheme effective = NeutralEffective();
        ComponentRegistry empty = new();
        ComponentRenderer renderer = new(
            empty,
            new ComponentVariantResolver(),
            new TextSectionContentMapper(new ButtonGroupResolver(new UmbfyLinkResolver(), new PropertyEditorValueValidator())),
            new StubThemeManagement(effective),
            new AppearanceResolver(new DesignTokenValidator()),
            new ComponentAssetDependencyResolver(new StubThemeAssets()),
            NullLogger<ComponentRenderer>.Instance,
            new ComponentRenderingDiagnostics());

        ComponentRenderContext failed = await renderer.BuildTextSectionAsync(new TextSectionRenderRequest(
            "site-default",
            "H",
            "B",
            null,
            null,
            null,
            null));

        Assert.False(failed.IsSuccess);
        Assert.Equal("component-not-found", failed.ErrorCode);
        Assert.DoesNotContain("stack", failed.ErrorMessage ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BlockGridMapper_MapsComponentIdsToElementAliases()
    {
        ComponentRegistry registry = new();
        registry.Register(TextSectionComponent.Instance);
        BlockGridComponentMapper mapper = new(registry);
        IBlockGridIntegrationBoundary boundary = mapper;

        Assert.Equal(ComponentSchemaAliases.TextSectionContent, boundary.TryMapComponentToElementAlias(StarterKitConstants.TextSectionComponentId));
        Assert.Equal(ComponentSchemaAliases.TextSectionSettings, boundary.TryMapComponentToSettingsAlias(StarterKitConstants.TextSectionComponentId));
        Assert.Equal(StarterKitConstants.TextSectionComponentId, boundary.TryMapElementAliasToComponentId("umbfyTextSection"));
        Assert.Null(boundary.TryMapComponentToElementAlias("umbfy.component.missing"));
    }

    [Fact]
    public void SchemaAliases_AreStableAndVersioned()
    {
        Assert.Equal("umbfyTextSection", ComponentSchemaAliases.TextSectionContent);
        Assert.Equal("umbfyTextSectionSettings", ComponentSchemaAliases.TextSectionSettings);
        Assert.Equal("umbfyButton", ComponentSchemaAliases.Button);
        Assert.Equal("starter-kit-component-schema-v12", ComponentSchemaAliases.SchemaInstallerVersion);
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

    private sealed class StubThemeManagement : IThemeManagementService
    {
        private readonly EffectiveTheme _effective;

        public StubThemeManagement(EffectiveTheme effective) => _effective = effective;

        public Task<IReadOnlyList<ThemeDefinition>> ListAvailableThemesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ThemeDefinition>>([_effective.Leaf]);

        public Task<EffectiveTheme> GetEffectivePublishedAsync(string themeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_effective);

        public Task<EffectiveTheme> GetEffectiveForSiteAsync(ThemeSiteScope scope, CancellationToken cancellationToken = default) =>
            Task.FromResult(_effective);

        public Task<ThemeRevision?> GetDraftAsync(string themeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ThemeRevision?>(null);

        public Task<ThemeRevision?> GetPublishedRevisionAsync(string themeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ThemeRevision?>(null);

        public Task<ThemeRecord> UpsertThemeAsync(ThemeMetadata metadata, long? expectedRowVersion, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ThemeRevision> SaveDraftAsync(string themeId, ThemeConfiguration configuration, string? changeDescription, string? createdBy, long expectedThemeRowVersion, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ThemeConfigurationValidationResult> ValidateAsync(ThemeConfiguration configuration, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EffectiveTheme> PreviewDraftAsync(string themeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_effective);

        public Task<ThemeRevision> PublishAsync(string themeId, Guid draftRevisionId, long expectedThemeRowVersion, string? publishedBy, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ThemeActivation> ActivateAsync(ThemeSiteScope scope, string themeId, long? expectedActivationRowVersion, string? updatedBy, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<ThemeRevision>> GetRevisionHistoryAsync(string themeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ThemeRevision>>([]);

        public Task<ThemeRevision> RollbackAsync(string themeId, Guid targetRevisionId, long expectedThemeRowVersion, string? rolledBackBy, string? changeDescription, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<string> ExportAsync(string themeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ThemeImportResult> ImportAsync(string json, bool dryRun, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubThemeAssets : IThemeAssetResolver
    {
        public Task<ThemeStylesheetReference?> ResolvePublishedAsync(string siteScopeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ThemeStylesheetReference?>(new ThemeStylesheetReference(
                siteScopeId,
                StarterKitConstants.DefaultThemeId,
                Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                "themes/neutral.abc123.css",
                "/assets/umbfy/themes/neutral.abc123.css",
                "abc123",
                "text/css",
                null,
                false));

        public Task<ThemeStylesheetReference?> ResolveForThemeAsync(string themeId, Guid revisionId, CancellationToken cancellationToken = default) =>
            ResolvePublishedAsync("site-default", cancellationToken);
    }
}
