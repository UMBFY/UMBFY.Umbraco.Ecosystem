using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.Apply;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Composers;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.HubDiagnostics;
using UMBFY.Umbraco.ContentStudio.HubRegistration;
using UMBFY.Umbraco.Internal.Persistence;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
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
    public void Compose_RegistersUmbfyServicesAsSingletons()
    {
        ServiceCollection services = Compose();

        // Framework plumbing from AddHttpClient/AddOptions has its own lifetimes; every UMBFY service is a singleton.
        ServiceDescriptor[] owned = services.Where(IsUmbfyOwned).ToArray();
        Assert.NotEmpty(owned);
        Assert.All(owned, descriptor => Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime));
    }

    [Fact]
    public void Compose_RegistersAiConnectionServicesAndOneEgressPipeline()
    {
        ServiceCollection services = Compose(times: 2);

        Assert.Single(services, d => d.ServiceType == typeof(AiEgressRegistrationMarker));
        Assert.Single(services, d => d.ServiceType == typeof(IAiConnectionService));
        Assert.Single(services, d => d.ServiceType == typeof(IAiConnectionStore));
        Assert.Single(services, d => d.ServiceType == typeof(IAiCredentialProtector));
        Assert.Single(services, d => d.ServiceType == typeof(IAiKeyRingHealthService));
        Assert.Single(services, d => d.ServiceType == typeof(IAiTransmissionConsentService));
        Assert.Single(services, d => d.ServiceType == typeof(IAiConnectionAuditService));
        Assert.Single(services, d => d.ServiceType == typeof(IAiOutboundHttpGateway));
    }

    [Fact]
    public void Compose_BindsSafeAiOptionDefaults()
    {
        ServiceCollection services = Compose();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());

        using ServiceProvider provider = services.BuildServiceProvider();
        ContentStudioAiOptions options = provider.GetRequiredService<IOptions<ContentStudioAiOptions>>().Value;

        Assert.False(options.DurableKeyRingAttested);
        Assert.Empty(options.AllowedOutboundHosts);
        Assert.True(options.AllowProviderPackageHosts);
        Assert.False(options.AllowPrivateNetworkEndpoints);
        Assert.False(options.AllowLocalOllamaEndpoints);
        Assert.Equal(ContentStudioAiConstants.ConsentPolicyVersion, options.ConsentPolicyVersion);
    }

    [Fact]
    public void Compose_BindsAiOptionsFromTheUmbfySection()
    {
        ServiceCollection services = Compose();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["UMBFY:ContentStudio:Ai:DurableKeyRingAttested"] = "true",
                ["UMBFY:ContentStudio:Ai:AllowedOutboundHosts:0"] = "api.provider.example",
            })
            .Build());

        using ServiceProvider provider = services.BuildServiceProvider();
        ContentStudioAiOptions options = provider.GetRequiredService<IOptions<ContentStudioAiOptions>>().Value;

        Assert.True(options.DurableKeyRingAttested);
        Assert.Equal(["api.provider.example"], options.AllowedOutboundHosts);
    }

    private static bool IsUmbfyOwned(ServiceDescriptor descriptor) =>
        descriptor.ServiceType.Namespace?.StartsWith("UMBFY.", StringComparison.Ordinal) == true
        || (descriptor.ServiceType.IsGenericType
            && descriptor.ServiceType.GetGenericArguments().Any(a => a.Namespace?.StartsWith("UMBFY.", StringComparison.Ordinal) == true)
            && descriptor.ServiceType.Namespace?.StartsWith("Microsoft.", StringComparison.Ordinal) != true);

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
    public void Compose_RegistersGenerationJobServicesAndHostedWorker_WithoutGenerationNotificationHandlers()
    {
        ServiceCollection services = Compose(times: 2);

        Assert.Single(services, d => d.ServiceType == typeof(IGenerationJobStore));
        Assert.Single(services, d => d.ServiceType == typeof(IGenerationJobService));
        Assert.Single(services, d => d.ServiceType == typeof(IProposalStore));
        Assert.Single(services, d => d.ServiceType == typeof(IProposalService));
        Assert.Single(services, d => d.ServiceType == typeof(IApplyStore));
        Assert.Single(services, d => d.ServiceType == typeof(IProposalApplyService));
        Assert.Single(services, d => d.ServiceType == typeof(IProposalRevertService));
        Assert.Single(services, d => d.ServiceType == typeof(IContentStudioDraftWriter));
        Assert.Single(services, d => d.ServiceType == typeof(IGenerationPlanBuilder));
        Assert.Single(services, d => d.ServiceType == typeof(IGenerationContextAssembler));
        Assert.Single(services, d => d.ServiceType == typeof(IContextIntelligenceAssembler));
        Assert.Single(services, d => d.ServiceType == typeof(IGenerationContentReader));
        Assert.Single(services, d => d.ServiceType == typeof(IGenerationWorkspaceService));
        Assert.Single(services, d => d.ServiceType == typeof(IPagePlanningService));
        Assert.Single(services, d => d.ImplementationType == typeof(PagePlanningJobExecutor));
        ServiceDescriptor executor = Assert.Single(services, d => d.ServiceType == typeof(IGenerationJobExecutor));
        Assert.Equal(typeof(DispatchingGenerationJobExecutor), executor.ImplementationType);
        Assert.DoesNotContain(services, d =>
            d.ImplementationType?.Name.Contains("FakeGeneration", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(services, d =>
            d.ImplementationType?.Name.Contains("OpenAi", StringComparison.OrdinalIgnoreCase) == true);
        Assert.Contains(services, d =>
            d.ImplementationType == typeof(GenerationJobWorker)
            || d.ServiceType == typeof(GenerationJobWorker));
        // Keep generation opt-in: the only newly registered notification handler is the SQLite guard's
        // startup diagnostic. It neither generates content nor reacts to content changes.
        ServiceDescriptor notificationHandler = Assert.Single(services, d =>
            d.ServiceType.Name.Contains("NotificationHandler", StringComparison.Ordinal));
        Assert.Equal(typeof(INotificationHandler<UmbracoApplicationStartingNotification>), notificationHandler.ServiceType);
        Assert.Equal(typeof(SqliteWriterFirstRelationsStatus.Reporter), notificationHandler.ImplementationType);
        Assert.DoesNotContain(services, d => d.ServiceType.Name.Contains("RecurringBackgroundJob", StringComparison.Ordinal));
    }

    [Fact]
    public void Compose_RegistersBusinessIntelligenceServices()
    {
        ServiceCollection services = Compose(times: 2);

        Assert.Single(services, d => d.ServiceType == typeof(IBusinessProfileStore));
        Assert.Single(services, d => d.ServiceType == typeof(IBusinessProfileService));
        Assert.Single(services, d => d.ServiceType == typeof(IBusinessWebsiteRootValidator));
        Assert.Single(services, d => d.ServiceType == typeof(IBusinessCultureCatalog));
        Assert.Single(services, d => d.ServiceType == typeof(IBusinessBrandMediaValidator));
        Assert.Single(services, d => d.ServiceType == typeof(IBusinessKnowledgeContentValidator));
        ServiceDescriptor store = Assert.Single(services, d => d.ServiceType == typeof(IBusinessProfileStore));
        Assert.Equal(typeof(NPocoBusinessProfileStore), store.ImplementationType);
        ServiceDescriptor service = Assert.Single(services, d => d.ServiceType == typeof(IBusinessProfileService));
        Assert.Equal(typeof(BusinessProfileService), service.ImplementationType);
    }

    [Fact]
    public void Compose_RegistersComponentIntelligenceServices()
    {
        ServiceCollection services = Compose(times: 2);

        Assert.Single(services, d => d.ServiceType == typeof(ComponentIntelligenceCatalogueCache));
        ServiceDescriptor intelligence = Assert.Single(services, d => d.ServiceType == typeof(IComponentIntelligenceService));
        Assert.Equal(typeof(ComponentIntelligenceService), intelligence.ImplementationType);
    }

    [Fact]
    public void Compose_BindsSafeJobOptionDefaults()
    {
        ServiceCollection services = Compose();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());

        using ServiceProvider provider = services.BuildServiceProvider();
        ContentStudioAiJobsOptions options = provider.GetRequiredService<IOptions<ContentStudioAiJobsOptions>>().Value;

        Assert.True(options.Enabled);
        Assert.True(options.WorkerEnabled);
        Assert.False(options.RequireFourEyes);
        Assert.Equal(30, options.RetentionDaysTerminalJobs);
        Assert.Equal(180, options.AppliedValueRetentionDays);
        Assert.Equal(3, options.MaxAttempts);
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
