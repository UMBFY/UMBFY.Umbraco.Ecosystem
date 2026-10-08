using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Components;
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
    private readonly IOptions<StarterKitOptions> _options;

    public StarterKitBootstrapHostedService(
        IThemeRegistry themeRegistry,
        IComponentRegistry componentRegistry,
        IEnumerable<IThemeProvider> themeProviders,
        IOptions<StarterKitOptions> options)
    {
        _themeRegistry = themeRegistry;
        _componentRegistry = componentRegistry;
        _themeProviders = themeProviders;
        _options = options;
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

        if (!_componentRegistry.TryGet(TextSectionComponent.Instance.Id, out _))
        {
            _componentRegistry.Register(TextSectionComponent.Instance);
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
