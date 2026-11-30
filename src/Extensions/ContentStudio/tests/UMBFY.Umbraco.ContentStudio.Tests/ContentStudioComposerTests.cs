using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.ContentStudio.Composers;
using UMBFY.Umbraco.ContentStudio.HubDiagnostics;
using UMBFY.Umbraco.ContentStudio.HubRegistration;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.DependencyInjection;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContentStudioComposerTests
{
    [Fact]
    public void Compose_RegistersModuleHubPackageAndDiagnostics()
    {
        ServiceCollection services = Compose();

        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.IsType<ContentStudioModule>(provider.GetRequiredService<IContentStudioModule>());
        Assert.IsType<ContentStudioUmbfyPackage>(Assert.Single(provider.GetServices<IUmbfyPackage>()));
        Assert.IsType<ContentStudioDiagnosticsProvider>(Assert.Single(provider.GetServices<IUmbfyPackageDiagnosticsProvider>()));
    }

    [Fact]
    public void Compose_RegistersSingletons()
    {
        ServiceCollection services = Compose();

        Assert.All(services, descriptor => Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime));
    }

    [Fact]
    public void Compose_IsIdempotent_SoTheHubRegistryNeverSeesADuplicateId()
    {
        ServiceCollection services = Compose(times: 2);

        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.Single(services, d => d.ServiceType == typeof(IContentStudioModule));
        var registry = new UmbfyPackageRegistry(provider.GetServices<IUmbfyPackage>());
        Assert.NotNull(registry.GetById(ContentStudioConstants.PackageId));
        Assert.Equal(1, registry.Count);
    }

    [Fact]
    public void Compose_RegistersNoBackgroundWorkOrNotificationHandlers()
    {
        ServiceCollection services = Compose();

        Assert.DoesNotContain(services, d => d.ServiceType.Name.Contains("HostedService", StringComparison.Ordinal));
        Assert.DoesNotContain(services, d => d.ServiceType.Name.Contains("NotificationHandler", StringComparison.Ordinal));
        Assert.DoesNotContain(services, d => d.ServiceType.Name.Contains("RecurringBackgroundJob", StringComparison.Ordinal));
    }

    private static ServiceCollection Compose(int times = 1)
    {
        var services = new ServiceCollection();
        IUmbracoBuilder builder = UmbracoBuilderStub.Create(services);
        for (int i = 0; i < times; i++)
        {
            new ContentStudioComposer().Compose(builder);
        }

        return services;
    }

    /// <summary>Exposes only <see cref="IUmbracoBuilder.Services"/>; any other member fails the test.</summary>
    public class UmbracoBuilderStub : DispatchProxy
    {
        private IServiceCollection? _services;

        public static IUmbracoBuilder Create(IServiceCollection services)
        {
            IUmbracoBuilder builder = DispatchProxy.Create<IUmbracoBuilder, UmbracoBuilderStub>();
            ((UmbracoBuilderStub)(object)builder)._services = services;
            return builder;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == "get_Services"
                ? _services
                : throw new NotSupportedException($"The composer touched IUmbracoBuilder.{targetMethod?.Name}.");
    }
}
