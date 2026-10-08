using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.Health;
using UMBFY.Umbraco.Shared.PackageRegistry;
using UMBFY.Umbraco.Shared.Support;

namespace UMBFY.Umbraco.Shared.DependencyInjection;

/// <summary>
/// Registration helpers for UMBFY packages that participate in the shared package registry.
/// These live in Shared so extension packages do not require the Hub NuGet package at install time.
/// Hub discovers registered packages when it is installed separately.
/// </summary>
public static class UmbfyPackageServiceCollectionExtensions
{
    public static IServiceCollection AddUmbfyPackage<TPackage>(this IServiceCollection services)
        where TPackage : class, IUmbfyPackage
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IUmbfyPackage, TPackage>());
        return services;
    }

    public static IServiceCollection AddUmbfyPackageConfigurationProvider<TProvider>(this IServiceCollection services)
        where TProvider : class, IUmbfyPackageConfigurationProvider
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IUmbfyPackageConfigurationProvider, TProvider>());
        return services;
    }

    public static IServiceCollection AddUmbfyPackageHealthProvider<TProvider>(this IServiceCollection services)
        where TProvider : class, IUmbfyPackageHealthProvider
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IUmbfyPackageHealthProvider, TProvider>());
        return services;
    }

    public static IServiceCollection AddUmbfyPackageSupportProvider<TProvider>(this IServiceCollection services)
        where TProvider : class, IUmbfyPackageSupportProvider
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IUmbfyPackageSupportProvider, TProvider>());
        return services;
    }

    public static IServiceCollection AddUmbfyPackageDiagnosticsProvider<TProvider>(this IServiceCollection services)
        where TProvider : class, IUmbfyPackageDiagnosticsProvider
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IUmbfyPackageDiagnosticsProvider, TProvider>());
        return services;
    }
}
