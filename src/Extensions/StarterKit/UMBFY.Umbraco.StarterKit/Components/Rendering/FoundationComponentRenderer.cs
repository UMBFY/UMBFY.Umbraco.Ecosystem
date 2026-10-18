using System.Diagnostics;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.Components.Assets;
using UMBFY.Umbraco.StarterKit.Components.Models;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.Components.Rendering;

public interface IFoundationComponentRenderer
{
    Task<(HeroRenderModel Model, ComponentRenderContext Context)> BuildHeroAsync(
        HeroContent content,
        string? variantId,
        string siteScopeId,
        ComponentAppearanceSettings? sectionAppearance = null,
        CancellationToken cancellationToken = default);
}

public sealed class FoundationComponentRenderer : IFoundationComponentRenderer
{
    private readonly IComponentRegistry _registry;
    private readonly IComponentVariantResolver _variants;
    private readonly IThemeManagementService _themes;
    private readonly AppearanceResolver _appearance;
    private readonly IComponentAssetDependencyResolver _assets;
    private readonly ComponentRenderingDiagnostics _diagnostics;
    private readonly ILogger<FoundationComponentRenderer> _logger;

    public FoundationComponentRenderer(
        IComponentRegistry registry,
        IComponentVariantResolver variants,
        IThemeManagementService themes,
        AppearanceResolver appearance,
        IComponentAssetDependencyResolver assets,
        ComponentRenderingDiagnostics diagnostics,
        ILogger<FoundationComponentRenderer> logger)
    {
        _registry = registry;
        _variants = variants;
        _themes = themes;
        _appearance = appearance;
        _assets = assets;
        _diagnostics = diagnostics;
        _logger = logger;
    }

    public async Task<(HeroRenderModel Model, ComponentRenderContext Context)> BuildHeroAsync(
        HeroContent content,
        string? variantId,
        string siteScopeId,
        ComponentAppearanceSettings? sectionAppearance = null,
        CancellationToken cancellationToken = default)
    {
        Stopwatch sw = Stopwatch.StartNew();
        try
        {
            IComponentDescriptor component = _registry.GetRequired(StarterKitConstants.HeroComponentId);
            ComponentVariant variant = _variants.Resolve(component, variantId);
            string viewPath = _variants.ResolveViewName(component, variant);
            EffectiveTheme theme = await _themes
                .GetEffectiveForSiteAsync(new ThemeSiteScope(siteScopeId), cancellationToken)
                .ConfigureAwait(false);

            ComponentAppearanceSettings componentAppearance = component.DefaultAppearance;
            if (variant.Id.StartsWith("centered", StringComparison.OrdinalIgnoreCase))
            {
                componentAppearance = componentAppearance with { Alignment = "center" };
            }

            ResolvedAppearance appearance = _appearance.Resolve(
                theme.Tokens,
                component: componentAppearance,
                section: sectionAppearance);

            ComponentAssetSet assets = await _assets
                .ResolveAsync(siteScopeId, [component], cancellationToken)
                .ConfigureAwait(false);

            bool overlay = variant.Id is "background" or "video";
            bool centered = variant.Id.Contains("centered", StringComparison.Ordinal)
                            || variant.Id is "background" or "video";
            HeroSettings settings = new(
                variant.Id,
                sectionAppearance ?? componentAppearance,
                TextAlignment: centered ? "center" : "start",
                MediaPosition: variant.Id.Contains("split-right", StringComparison.Ordinal) ? "start" : "end",
                UseOverlay: overlay,
                PrioritizeImage: true);

            string css = string.Join(' ',
            [
                "umbfy-component",
                "umbfy-component--hero",
                "umbfy-component--variant-" + variant.Id,
                "umbfy-align-" + appearance.Alignment,
            ]);

            HeroRenderModel model = new(
                content,
                settings,
                variant,
                appearance,
                theme.ThemeId,
                css,
                assets.ThemeStylesheet?.PublicUrl);

            sw.Stop();
            _diagnostics.RecordRender(sw.Elapsed, true, content.Heading.Length + 512);
            ComponentRenderContext context = new(
                component,
                variant,
                viewPath,
                model,
                settings,
                theme,
                appearance,
                assets.ThemeStylesheet,
                assets.DependencyKeys,
                [$"render-ms:{(long)sw.Elapsed.TotalMilliseconds}"],
                true);
            return (model, context);
        }
        catch (Exception ex)
        {
            sw.Stop();
            _diagnostics.RecordRender(sw.Elapsed, false, 0);
            _logger.LogError(ex, "Hero render failed");
            ComponentRenderContext failed = ComponentRenderContext.Failure("hero-render-failed", "The hero could not be rendered.");
            HeroRenderModel empty = new(
                new HeroContent("Unavailable"),
                new HeroSettings("centered", ComponentAppearanceSettings.TextSectionDefaults),
                new ComponentVariant("centered", "Centered", string.Empty),
                null!,
                string.Empty,
                "umbfy-component umbfy-component--hero",
                null);
            return (empty, failed);
        }
    }
}
