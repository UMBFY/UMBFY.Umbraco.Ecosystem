using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.HubConfiguration;
using UMBFY.Umbraco.MediaOrder.HubDiagnostics;
using UMBFY.Umbraco.MediaOrder.HubRegistration;
using UMBFY.Umbraco.MediaOrder.Services;
using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.MediaOrder.Composers;

public sealed class MediaOrderComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services
            .AddOptions<MediaOrderOptions>()
            .Bind(builder.Config.GetSection(MediaOrderOptions.SectionName))
            .ValidateOnStart();

        builder.Services.AddSingleton<IValidateOptions<MediaOrderOptions>, MediaOrderOptionsValidator>();
        builder.Services.AddSingleton<UmbfyOptionsOverrideStore<MediaOrderOptions>>();
        builder.Services.AddSingleton<IConfigureOptions<MediaOrderOptions>, MediaOrderOptionsOverrideConfigurer>();
        builder.Services.AddSingleton<IMediaOrderModule, MediaOrderModule>();
        builder.Services.AddUmbfyPackage<MediaOrderUmbfyPackage>();
        builder.Services.AddUmbfyPackageConfigurationProvider<MediaOrderConfigurationProvider>();
        builder.Services.AddUmbfyPackageDiagnosticsProvider<MediaOrderDiagnosticsProvider>();
        builder.Services.AddSingleton<IMediaOrderConfigurationService, MediaOrderConfigurationService>();
        builder.Services.DecorateMediaListViewService();
    }
}
