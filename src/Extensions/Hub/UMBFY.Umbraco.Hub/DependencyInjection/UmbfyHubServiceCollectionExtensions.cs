using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.DependencyInjection;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.Health;
using UMBFY.Umbraco.Shared.PackageRegistry;
using UMBFY.Umbraco.Shared.Support;

namespace UMBFY.Umbraco.Hub.DependencyInjection;

/// <summary>
/// Compatibility wrappers that forward to <see cref="UmbfyPackageServiceCollectionExtensions"/> in Shared.
/// Prefer <c>UMBFY.Umbraco.Shared.DependencyInjection</c> from extension packages so Hub remains optional.
/// </summary>
public static class UmbfyHubServiceCollectionExtensions
{
    public static IServiceCollection AddUmbfyPackage<TPackage>(this IServiceCollection services)
        where TPackage : class, IUmbfyPackage
        => UmbfyPackageServiceCollectionExtensions.AddUmbfyPackage<TPackage>(services);

    public static IServiceCollection AddUmbfyPackageConfigurationProvider<TProvider>(this IServiceCollection services)
        where TProvider : class, IUmbfyPackageConfigurationProvider
        => UmbfyPackageServiceCollectionExtensions.AddUmbfyPackageConfigurationProvider<TProvider>(services);

    public static IServiceCollection AddUmbfyPackageHealthProvider<TProvider>(this IServiceCollection services)
        where TProvider : class, IUmbfyPackageHealthProvider
        => UmbfyPackageServiceCollectionExtensions.AddUmbfyPackageHealthProvider<TProvider>(services);

    public static IServiceCollection AddUmbfyPackageSupportProvider<TProvider>(this IServiceCollection services)
        where TProvider : class, IUmbfyPackageSupportProvider
        => UmbfyPackageServiceCollectionExtensions.AddUmbfyPackageSupportProvider<TProvider>(services);

    public static IServiceCollection AddUmbfyPackageDiagnosticsProvider<TProvider>(this IServiceCollection services)
        where TProvider : class, IUmbfyPackageDiagnosticsProvider
        => UmbfyPackageServiceCollectionExtensions.AddUmbfyPackageDiagnosticsProvider<TProvider>(services);
}
