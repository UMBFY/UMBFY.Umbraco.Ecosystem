using Microsoft.AspNetCore.Mvc.ViewComponents;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.Composers;

/// <summary>
/// Registers built-in neutral theme and demonstration component after DI is ready.
/// </summary>
public sealed class StarterKitBootstrapHostedService : IHostedService
{
    private readonly IThemeRegistry _themeRegistry;
    private readonly IComponentRegistry _componentRegistry;
    private readonly IEnumerable<IThemeProvider> _themeProviders;
    private readonly IEnumerable<ICustomComponentVariantProvider> _variantProviders;
    private readonly CustomLayoutStylesheets _layoutStylesheets;
    private readonly ILogger<StarterKitBootstrapHostedService> _logger;
    private readonly IOptions<StarterKitOptions> _options;
    private readonly IViewComponentDescriptorCollectionProvider? _viewComponents;

    public StarterKitBootstrapHostedService(
        IThemeRegistry themeRegistry,
        IComponentRegistry componentRegistry,
        IEnumerable<IThemeProvider> themeProviders,
        IEnumerable<ICustomComponentVariantProvider> variantProviders,
        CustomLayoutStylesheets layoutStylesheets,
        ILogger<StarterKitBootstrapHostedService> logger,
        IOptions<StarterKitOptions> options,
        IViewComponentDescriptorCollectionProvider? viewComponents = null)
    {
        _themeRegistry = themeRegistry;
        _componentRegistry = componentRegistry;
        _themeProviders = themeProviders;
        _variantProviders = variantProviders;
        _layoutStylesheets = layoutStylesheets;
        _logger = logger;
        _options = options;
        _viewComponents = viewComponents;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_options.Value.RegisterBuiltInDefaults)
        {
            return Task.CompletedTask;
        }

        foreach (IThemeProvider provider in _themeProviders)
        {
            foreach (ThemeDefinition theme in provider.GetThemes())
            {
                if (!_themeRegistry.TryGet(theme.Metadata.Id, out _))
                {
                    _themeRegistry.Register(theme);
                }
            }
        }

        // #438: a developer's own layouts join each component as it registers, so the style pickers the schema
        // installer writes next already offer them. Built-in layouts keep their place and their order.
        IComponentRegistry registry = Extended();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        if (InqivoFormIntegration.IsAvailable(_viewComponents) &&
            !registry.TryGet(InqivoFormComponent.Instance.Id, out _))
        {
            registry.Register(InqivoFormComponent.Instance);
        }

        return Task.CompletedTask;
    }

    private IComponentRegistry Extended()
    {
        List<CustomComponentVariant> registered = [.. _variantProviders.SelectMany(p => p.GetVariants())];
        if (registered.Count == 0)
        {
            return _componentRegistry;
        }

        // The packaged components are not registered yet, so "does this component exist, and does it already use
        // this layout id?" is answered from the registrations themselves.
        Dictionary<string, IReadOnlyList<string>> packaged = new(StringComparer.Ordinal);
        ComponentRegistry probe = new();
        FoundationComponentRegistration.RegisterAll(probe);
        MarketingComponentRegistration.RegisterAll(probe);
        foreach (IComponentDescriptor component in probe.GetAll())
        {
            packaged[component.Id] = [.. component.SupportedVariants.Select(v => v.Id)];
        }

        IReadOnlyDictionary<string, IReadOnlyList<CustomComponentVariant>> accepted = CustomComponentVariants.Accept(
            registered,
            id => packaged.TryGetValue(id, out IReadOnlyList<string>? ids) ? ids : null,
            _logger);

        // Only the layouts that were accepted may contribute a stylesheet to a page.
        _layoutStylesheets.Publish(accepted.SelectMany(p => p.Value));

        return accepted.Count == 0 ? _componentRegistry : new VariantExtendingRegistry(_componentRegistry, accepted);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
