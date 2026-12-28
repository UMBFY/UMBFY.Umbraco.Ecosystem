using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Demo;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class ComponentLibraryDocumentTests
{
    [Fact]
    public async Task RenderHtml_IncludesEveryCatalogVariant()
    {
        ComponentLibraryDocument library = CreateLibrary();
        string html = await library.RenderHtmlAsync();
        Assert.Contains("UMBFY Component Library", html, StringComparison.Ordinal);

        IReadOnlyList<(string ComponentId, string VariantId)> expected = library.ExpectedVariants();
        Assert.True(expected.Count >= 80, $"Expected a full variant matrix, found {expected.Count}");

        foreach ((string componentId, string variantId) in expected)
        {
            string key = componentId.StartsWith("umbfy.component.", StringComparison.Ordinal)
                ? componentId["umbfy.component.".Length..]
                : componentId;
            // Each variant has a stable article anchor regardless of markup data-attribute naming.
            Assert.Contains($"id=\"lib-{key}-{variantId}\"", html, StringComparison.Ordinal);
            Assert.Contains($"data-umbfy-variant=\"{variantId}\"", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task RenderComponentHtml_PutsSiteChromeAfterTokens_AndReportsHeight()
    {
        ComponentLibraryDocument library = CreateLibrary();
        string? html = await library.RenderComponentHtmlAsync(StarterKitConstants.HeroComponentId, "centered");
        Assert.NotNull(html);

        Assert.Contains("data-umbfy-theme=\"umbfy.theme.neutral\"", html, StringComparison.Ordinal);
        Assert.Contains("<base href=\"/\"/>", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-playground-preview-size", html, StringComparison.Ordinal);
        Assert.Contains("/App_Plugins/UMBFY.StarterKit/umbfy-site.css", html, StringComparison.Ordinal);

        // Tokens must come before site chrome so umbfy-site.css Hero padding wins.
        int styleOpen = html.IndexOf("<style>", StringComparison.Ordinal);
        int siteCss = html.IndexOf("umbfy-site.css", StringComparison.Ordinal);
        Assert.True(styleOpen >= 0 && siteCss > styleOpen, "Token <style> must precede umbfy-site.css");

        // Playground previews omit re-emitted component contracts (those crushed Hero to space-6).
        Assert.DoesNotContain(".umbfy-component--hero {", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RenderComponentPageHtml_IncludesEveryVariantForThatComponent()
    {
        ComponentLibraryDocument library = CreateLibrary();
        string? html = await library.RenderComponentPageHtmlAsync(StarterKitConstants.HeroComponentId);
        Assert.NotNull(html);
        Assert.Contains("Hero", html, StringComparison.Ordinal);
        Assert.Contains("All ", html, StringComparison.Ordinal);
        Assert.Contains("variants with sample content", html, StringComparison.Ordinal);

        foreach ((string componentId, string variantId) in library.ExpectedVariants()
                     .Where(v => v.ComponentId == StarterKitConstants.HeroComponentId))
        {
            Assert.Contains($"id=\"lib-hero-{variantId}\"", html, StringComparison.Ordinal);
            Assert.Contains($"data-umbfy-variant=\"{variantId}\"", html, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("id=\"lib-feature-grid-", html, StringComparison.Ordinal);
        Assert.Contains("/__umbfy/validation/component-library/umbfy.component.feature-grid", html, StringComparison.Ordinal);
    }

    /// <summary>Shared with ComponentAcceptanceTests, which renders every variant through the same document.</summary>
    internal static ComponentLibraryDocument CreateLibrary()
    {
        DesignTokenValidator tokenValidator = new();
        ThemeConfigurationValidator validator = new(tokenValidator);
        ThemeRegistry registry = new(validator);
        registry.Register(NeutralTestTheme.Create());
        ThemeInheritanceResolver inheritance = new(registry, validator);
        EffectiveTheme effective = inheritance.ResolveEffective(StarterKitConstants.DefaultThemeId);

        UmbfyLinkResolver links = new();
        FoundationMarkupRenderer foundationMarkup = new();
        return new ComponentLibraryDocument(
            new MarketingMarkupRenderer(foundationMarkup, links),
            foundationMarkup,
            FoundationComponentsTests.CreateFoundationRenderer(),
            new ComponentVariantResolver(),
            inheritance,
            new ThemeCssCompiler(new CssVariableGenerator(), new CssOptimizer(), new AssetPipelineDiagnostics()),
            new ButtonGroupResolver(links, new PropertyEditorValueValidator()));
    }
}
