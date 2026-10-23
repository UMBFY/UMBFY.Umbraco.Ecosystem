using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Hub.Composers;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class HubLicenseContextRegistrationTests
{
    [Fact]
    public void Hub_ReplacesAPackagesFallback_WhenThePackageComposedFirst()
    {
        ServiceCollection services = new();
        services.AddSingleton<IUmbfyLicenseContext, PackageFallback>(); // e.g. Environment Manager's stand-in

        HubComposer.AddLicenseContext(services);

        ServiceDescriptor descriptor = Assert.Single(services, d => d.ServiceType == typeof(IUmbfyLicenseContext));
        Assert.Equal(typeof(CachedUmbfyLicenseContext), descriptor.ImplementationType);
    }

    [Fact]
    public void Hub_KeepsAHostsOwnLicenceContext()
    {
        ServiceCollection services = new();
        services.AddSingleton<IUmbfyLicenseContext, HostContext>();

        HubComposer.AddLicenseContext(services);

        ServiceDescriptor descriptor = Assert.Single(services, d => d.ServiceType == typeof(IUmbfyLicenseContext));
        Assert.Equal(typeof(HostContext), descriptor.ImplementationType);
    }

    private sealed class PackageFallback : IUmbfyFallbackLicenseContext
    {
        public Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyLicenseInfo.Unavailable(packageId, reason: "fallback"));
    }

    private sealed class HostContext : IUmbfyLicenseContext
    {
        public Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyLicenseInfo.Unavailable(packageId, reason: "host"));
    }
}
