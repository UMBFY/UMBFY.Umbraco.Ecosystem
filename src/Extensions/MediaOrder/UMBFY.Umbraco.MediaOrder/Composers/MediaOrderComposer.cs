using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.HubRegistration;
using UMBFY.Umbraco.MediaOrder.Services;
using UMBFY.Umbraco.Shared.PackageRegistry;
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
        builder.Services.AddSingleton<IMediaOrderModule, MediaOrderModule>();
        builder.Services.AddSingleton<IUmbfyPackage, MediaOrderUmbfyPackage>();
        builder.Services.AddSingleton<IMediaOrderConfigurationService, MediaOrderConfigurationService>();
        builder.Services.DecorateMediaListViewService();
    }
}
