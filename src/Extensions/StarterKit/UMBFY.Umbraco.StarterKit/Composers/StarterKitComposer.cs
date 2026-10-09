using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.DependencyInjection;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Backoffice;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.HubRegistration;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.StarterKit.Composers;

/// <summary>
/// Registers Starter Kit services with Umbraco.
/// </summary>
public sealed class StarterKitComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services
            .AddOptions<StarterKitOptions>()
            .Bind(builder.Config.GetSection(StarterKitOptions.SectionName))
            .ValidateOnStart();

        builder.Services.AddSingleton<IValidateOptions<StarterKitOptions>, StarterKitOptionsValidator>();
        builder.Services.AddSingleton<IStarterKitModule, StarterKitModule>();
        builder.Services.AddUmbfyPackage<StarterKitUmbfyPackage>();
        builder.Services.AddSingleton<DesignTokenValidator>();
        builder.Services.AddSingleton<AppearanceResolver>();
        builder.Services.AddSingleton<ThemeConfigurationValidator>();
        builder.Services.AddSingleton<IThemeRegistry, ThemeRegistry>();
        builder.Services.AddSingleton<IThemeResolver, ThemeResolver>();
        builder.Services.AddSingleton<IComponentRegistry, ComponentRegistry>();
        builder.Services.AddSingleton<ICssGenerator, CssVariableGenerator>();
        builder.Services.AddSingleton<BackofficeRegistrationStrategy>();
        builder.Services.AddSingleton<IThemeProvider, NeutralTestTheme>();
        builder.Services.AddHostedService<StarterKitBootstrapHostedService>();
    }
}
