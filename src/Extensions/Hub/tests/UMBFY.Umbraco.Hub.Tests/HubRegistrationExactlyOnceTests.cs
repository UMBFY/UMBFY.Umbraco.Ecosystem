using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Umbraco.Collaboration;
using UMBFY.Umbraco.Collaboration.HubRegistration;
using UMBFY.Umbraco.ContentGuard;
using UMBFY.Umbraco.ContentGuard.HubRegistration;
using UMBFY.Umbraco.EnvironmentManager;
using UMBFY.Umbraco.EnvironmentManager.HubRegistration;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Shared.DependencyInjection;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.MediaOrder;
using UMBFY.Umbraco.MediaOrder.HubRegistration;
using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class HubRegistrationExactlyOnceTests
{
    [Fact]
    public void Multi_Package_Registration_Yields_Single_Hub_Module_And_Registry()
    {
        ServiceCollection services = new();

        // Simulate HubComposer running once per package dependency graph.
        for (int i = 0; i < 3; i++)
        {
            services.TryAddSingleton<IHubModule, HubModule>();
            services.TryAddSingleton<IUmbfyPackageRegistry, UmbfyPackageRegistry>();
            services.TryAddSingleton<HubConfigurationCatalog>();
        }

        services.AddUmbfyPackage<HubUmbfyPackage>();
        services.AddUmbfyPackage<MediaOrderUmbfyPackage>();
        services.AddUmbfyPackage<CollaborationUmbfyPackage>();
        services.AddUmbfyPackage<ContentGuardUmbfyPackage>();
        services.AddUmbfyPackage<EnvironmentManagerUmbfyPackage>();

        // Duplicate package registration attempts must remain exactly-once via TryAddEnumerable.
        services.AddUmbfyPackage<HubUmbfyPackage>();
        services.AddUmbfyPackage<MediaOrderUmbfyPackage>();

        services.AddUmbfyPackageConfigurationProvider<StubConfigProvider>();
        services.AddUmbfyPackageConfigurationProvider<StubConfigProvider>();

        ServiceProvider provider = services.BuildServiceProvider();

        Assert.Single(provider.GetServices<IHubModule>());
        Assert.Single(provider.GetServices<IUmbfyPackageRegistry>());
        Assert.Single(provider.GetServices<HubConfigurationCatalog>());

        IUmbfyPackageRegistry registry = provider.GetRequiredService<IUmbfyPackageRegistry>();
        Assert.Equal(5, registry.Count);
        Assert.Equal(HubConstants.SectionAlias, HubConstants.SectionAlias);
        Assert.Equal(
            new[]
            {
                CollaborationConstants.PackageId,
                ContentGuardConstants.PackageId,
                EnvironmentManagerConstants.PackageId,
                HubConstants.PackageId,
                MediaOrderConstants.PackageId,
            }.OrderBy(id => id, StringComparer.OrdinalIgnoreCase),
            registry.GetAll().Select(package => package.Id).OrderBy(id => id, StringComparer.OrdinalIgnoreCase));

        Assert.Single(provider.GetServices<IUmbfyPackageConfigurationProvider>());
    }

    [Fact]
    public void Duplicate_Package_Ids_Are_Rejected_By_Registry()
    {
        ServiceCollection services = new();
        services.AddUmbfyPackage<MediaOrderUmbfyPackage>();
        services.AddSingleton<IUmbfyPackage, DuplicateMediaOrderPackage>();
        services.AddSingleton<IUmbfyPackageRegistry, UmbfyPackageRegistry>();

        ServiceProvider provider = services.BuildServiceProvider();
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => provider.GetRequiredService<IUmbfyPackageRegistry>());
        Assert.Contains("Duplicate", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HubConfigurationCatalog_Rejects_Duplicate_Provider_PackageIds()
    {
        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry([new MediaOrderUmbfyPackage()]);
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            new HubConfigurationCatalog(
            [
                new StubConfigProvider(),
                new StubConfigProvider(),
            ],
            registry));

        Assert.Contains("Duplicate", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class StubConfigProvider : IUmbfyPackageConfigurationProvider
    {
        public string PackageId => MediaOrderConstants.PackageId;
        public bool HasConfiguration => true;

        public Task<UmbfyPackageConfigurationDefinition> GetDefinitionAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new UmbfyPackageConfigurationDefinition
            {
                PackageId = PackageId,
                Title = "Media Order",
                Categories = [],
            });

        public Task<UmbfyPackageConfigurationValue> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new UmbfyPackageConfigurationValue
            {
                PackageId = PackageId,
                Values = new Dictionary<string, object?>(),
            });

        public Task<UmbfyConfigurationValidationResult> ValidateAsync(
            UmbfyPackageConfigurationValue configuration,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(UmbfyConfigurationValidationResult.Success());

        public Task SaveAsync(
            UmbfyPackageConfigurationValue configuration,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class DuplicateMediaOrderPackage : IUmbfyPackage
    {
        public string Id => MediaOrderConstants.PackageId;
        public string Name => "Duplicate Media Order";
        public string Description => "Should fail";
        public string Version => "9.9.9";
        public string? Icon => null;
        public string? DocumentationUrl => null;
        public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;
        public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.None;
    }
}
