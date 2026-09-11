using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Hub.DependencyInjection;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.Hub.Composers;

/// <summary>
/// Registers the shared Hub shell and registry exactly once, even when multiple packages depend on Hub.
/// </summary>
public sealed class HubComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        // TryAdd* keeps registration idempotent if composition runs more than once.
        builder.Services.TryAddSingleton<IHubModule, HubModule>();
        builder.Services.TryAddSingleton<IUmbfyPackageRegistry, UmbfyPackageRegistry>();
        builder.Services.TryAddSingleton<HubConfigurationCatalog>();
        builder.Services.AddUmbfyPackage<HubUmbfyPackage>();
    }
}
