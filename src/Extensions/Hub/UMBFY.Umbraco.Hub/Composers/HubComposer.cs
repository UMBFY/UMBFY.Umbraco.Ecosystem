using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.Hub.Composers;

public sealed class HubComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.AddSingleton<IHubModule, HubModule>();
        builder.Services.AddSingleton<IUmbfyPackage, HubUmbfyPackage>();
        builder.Services.AddSingleton<IUmbfyPackageRegistry, UmbfyPackageRegistry>();
    }
}
