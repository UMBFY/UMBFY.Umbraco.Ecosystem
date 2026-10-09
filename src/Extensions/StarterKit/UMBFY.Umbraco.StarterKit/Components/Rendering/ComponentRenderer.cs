using System.Diagnostics;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.Components.Assets;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Models;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.Components.Rendering;

/// <summary>
/// Builds a typed render context for a component instance (no CSS recompilation).
/// </summary>
public interface IComponentRenderer
{
    Task<ComponentRenderContext> BuildTextSectionAsync(
        TextSectionRenderRequest request,
        CancellationToken cancellationToken = default);
}

public sealed record TextSectionRenderRequest(
    string SiteScopeId,
    string? Heading,
    string? Body,
    string? Introduction,
    IReadOnlyList<UmbfyButtonInput>? Buttons,
    string? VariantId,
    ComponentAppearanceSettings? SectionAppearance);

public sealed class ComponentRenderer : IComponentRenderer
{
    private readonly IComponentRegistry _registry;
    private readonly IComponentVariantResolver _variants;
    private readonly ITextSectionContentMapper _mapper;
    private readonly IThemeManagementService _themes;
    private readonly AppearanceResolver _appearance;
    private readonly IComponentAssetDependencyResolver _assets;
    private readonly ILogger<ComponentRenderer> _logger;
    private readonly ComponentRenderingDiagnostics _diagnostics;

    public ComponentRenderer(
        IComponentRegistry registry,
        IComponentVariantResolver variants,
        ITextSectionContentMapper mapper,
        IThemeManagementService themes,
        AppearanceResolver appearance,
        IComponentAssetDependencyResolver assets,
        ILogger<ComponentRenderer> logger,
        ComponentRenderingDiagnostics diagnostics)
    {
        _registry = registry;
        _variants = variants;
        _mapper = mapper;
        _themes = themes;
        _appearance = appearance;
        _assets = assets;
        _logger = logger;
        _diagnostics = diagnostics;
    }

    public async Task<ComponentRenderContext> BuildTextSectionAsync(
        TextSectionRenderRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Stopwatch sw = Stopwatch.StartNew();
        List<string> diagnostics = [];

        try
        {
            IComponentDescriptor component = _registry.GetRequired(StarterKitConstants.TextSectionComponentId);
            ComponentVariant variant = _variants.Resolve(component, request.VariantId);
            if (!string.Equals(variant.Id, request.VariantId ?? component.DefaultVariantId, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(request.VariantId))
            {
                diagnostics.Add("variant-fallback:" + variant.Id);
            }

            string viewPath = _variants.ResolveViewName(component, variant);
            TextSectionContent content = _mapper.MapContent(
                request.Heading,
                request.Body,
                request.Introduction,
                request.Buttons);
            TextSectionSettings settings = _mapper.MapSettings(variant.Id, request.SectionAppearance);

            EffectiveTheme theme = await _themes
                .GetEffectiveForSiteAsync(new ThemeSiteScope(request.SiteScopeId), cancellationToken)
                .ConfigureAwait(false);

            ComponentAppearanceSettings componentAppearance = component.DefaultAppearance;
            if (string.Equals(variant.Id, "centered", StringComparison.OrdinalIgnoreCase))
            {
                componentAppearance = componentAppearance with { Alignment = "center" };
            }

            ResolvedAppearance appearance = _appearance.Resolve(
                theme.Tokens,
                component: componentAppearance,
                section: settings.Appearance);

            ComponentAssetSet assets = await _assets
                .ResolveAsync(request.SiteScopeId, [component], cancellationToken)
                .ConfigureAwait(false);

            TextSectionRenderModel model = new(
                Content: content,
                Settings: settings,
                Variant: variant,
                Theme: theme,
                Appearance: appearance,
                Stylesheet: assets.ThemeStylesheet,
                ThemeScopeAttribute: theme.ThemeId,
                CssClasses: BuildCssClasses(variant, appearance));

            sw.Stop();
            _diagnostics.RecordRender(sw.Elapsed, success: true, htmlHintBytes: EstimateHtmlSize(content));
            diagnostics.Add($"render-ms:{(long)sw.Elapsed.TotalMilliseconds}");

            return new ComponentRenderContext(
                Component: component,
                Variant: variant,
                ViewPath: viewPath,
                Content: model,
                Settings: settings,
                Theme: theme,
                Appearance: appearance,
                Stylesheet: assets.ThemeStylesheet,
                AssetDependencies: assets.DependencyKeys,
                Diagnostics: diagnostics,
                IsSuccess: true);
        }
        catch (KeyNotFoundException ex)
        {
            sw.Stop();
            _diagnostics.RecordRender(sw.Elapsed, success: false, htmlHintBytes: 0);
            _logger.LogWarning(ex, "Component lookup failed");
            return ComponentRenderContext.Failure("component-not-found", "The requested component is unavailable.");
        }
        catch (Exception ex)
        {
            sw.Stop();
            _diagnostics.RecordRender(sw.Elapsed, success: false, htmlHintBytes: 0);
            _logger.LogError(ex, "Component render context failed");
            return ComponentRenderContext.Failure("component-render-failed", "The component could not be rendered.");
        }
    }

    private static string BuildCssClasses(ComponentVariant variant, ResolvedAppearance appearance)
    {
        List<string> classes =
        [
            "umbfy-component",
            "umbfy-component--text-section",
            "umbfy-component--variant-" + variant.Id,
            "umbfy-align-" + appearance.Alignment,
        ];
        return string.Join(' ', classes);
    }

    private static long EstimateHtmlSize(TextSectionContent content) =>
        content.Heading.Length + content.BodyHtml.Length + (content.Introduction?.Length ?? 0) + 256;
}

/// <summary>
/// Process-local rendering counters.
/// </summary>
public sealed class ComponentRenderingDiagnostics
{
    private long _renders;
    private long _failures;
    private long _lastMs;
    private long _lastHtmlBytes;

    public void RecordRender(TimeSpan duration, bool success, long htmlHintBytes)
    {
        Interlocked.Increment(ref _renders);
        if (!success)
        {
            Interlocked.Increment(ref _failures);
        }

        Interlocked.Exchange(ref _lastMs, (long)duration.TotalMilliseconds);
        Interlocked.Exchange(ref _lastHtmlBytes, htmlHintBytes);
    }

    public ComponentRenderingDiagnosticsSnapshot Snapshot() =>
        new(
            Interlocked.Read(ref _renders),
            Interlocked.Read(ref _failures),
            Interlocked.Read(ref _lastMs),
            Interlocked.Read(ref _lastHtmlBytes));
}

public sealed record ComponentRenderingDiagnosticsSnapshot(
    long Renders,
    long Failures,
    long LastRenderMilliseconds,
    long LastHtmlHintBytes);
