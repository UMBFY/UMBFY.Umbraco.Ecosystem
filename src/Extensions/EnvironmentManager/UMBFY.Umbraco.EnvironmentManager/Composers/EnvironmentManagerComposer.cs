using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.HubConfiguration;
using UMBFY.Umbraco.EnvironmentManager.HubDiagnostics;
using UMBFY.Umbraco.EnvironmentManager.HubRegistration;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Safety;
using UMBFY.Umbraco.EnvironmentManager.Services;
using UMBFY.Umbraco.Hub.DependencyInjection;
using UMBFY.Umbraco.Shared.Configuration;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.EnvironmentManager.Composers;

public sealed class EnvironmentManagerComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services
            .AddOptions<EnvironmentManagerOptions>()
            .Bind(builder.Config.GetSection(EnvironmentManagerOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<EnvironmentManagerOptions>, EnvironmentManagerOptionsValidator>();
        builder.Services.AddSingleton<UmbfyOptionsOverrideStore<EnvironmentManagerOptions>>();
        builder.Services.AddSingleton<IConfigureOptions<EnvironmentManagerOptions>, EnvironmentManagerOptionsOverrideConfigurer>();

        builder.Services.AddSingleton<IEnvironmentManagerModule, EnvironmentManagerModule>();
        builder.Services.AddUmbfyPackage<EnvironmentManagerUmbfyPackage>();
        builder.Services.AddUmbfyPackageConfigurationProvider<EnvironmentManagerConfigurationProvider>();
        builder.Services.AddUmbfyPackageDiagnosticsProvider<EnvironmentManagerDiagnosticsProvider>();

        builder.Services.AddSingleton<IEnvironmentRegistry, NPocoEnvironmentRegistry>();
        builder.Services.AddSingleton<IEnvironmentCapabilityCatalog, NullEnvironmentCapabilityCatalog>();
        builder.Services.AddSingleton<IRemoteMutationGateway, DenyRemoteMutationGateway>();
        builder.Services.AddSingleton<EnvironmentRegistryService>();
    }
}
