using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Branding;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Hub.Diagnostics;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Hub.Persistence;
using UMBFY.Umbraco.Hub.Services;
using UMBFY.Umbraco.Hub.UsageStatistics;
using UMBFY.Umbraco.Shared.DependencyInjection;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.PackageRegistry;
using UMBFY.Umbraco.Shared.Ratings;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;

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

        builder.Services
            .AddOptions<UmbfyEcosystemOptions>()
            .Configure(options => UmbfyEcosystemDefaults.Apply(
                options,
                builder.Config.GetSection(UmbfyEcosystemOptions.SectionName)));

        builder.Services
            .AddOptions<UmbfyHubBrandingOptions>()
            .Bind(builder.Config.GetSection(UmbfyHubBrandingOptions.SectionName));
        builder.Services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IPostConfigureOptions<ContentSettings>, UmbfyBackOfficeBrandingConfigurer>());
        UmbfyLoginBrandingManifestReader.Register(builder.Services);

        builder.Services.TryAddSingleton<IUmbfyFeedbackStore, JsonFileUmbfyFeedbackStore>();
        builder.Services.TryAddSingleton<IUmbfyRatingStore, JsonFileUmbfyRatingStore>();
        builder.Services.TryAddSingleton<FileUmbfyAttachmentStore>();
        builder.Services.TryAddSingleton<UmbfyEcosystemInstallStore>();
        builder.Services.TryAddSingleton<UmbfyDiagnosticsAggregator>();
        builder.Services.TryAddSingleton<UmbfyFeedbackService>();
        builder.Services.TryAddSingleton<UmbfyRatingService>();

        builder.Services.TryAddSingleton<IUmbfyEcosystemClient>(sp =>
        {
            UmbfyEcosystemOptions options = sp.GetRequiredService<IOptions<UmbfyEcosystemOptions>>().Value;
            if (HttpUmbfyEcosystemClient.IsEnabled(options))
            {
                IHttpClientFactory factory = sp.GetRequiredService<IHttpClientFactory>();
                HttpClient client = factory.CreateClient(nameof(HttpUmbfyEcosystemClient));
                return ActivatorUtilities.CreateInstance<HttpUmbfyEcosystemClient>(sp, client);
            }

            return ActivatorUtilities.CreateInstance<LocalUmbfyEcosystemClient>(sp);
        });

        builder.Services.TryAddSingleton<UmbfyInstallationRegistrar>();

        // The licence says whether there is a limit; the same connection counts it when there is one. A replaced
        // ecosystem client that cannot count gives no permission.
        builder.Services.TryAddSingleton<IUmbfyAllowanceClient>(sp => new LicensedUmbfyAllowanceClient(
            sp.GetRequiredService<IUmbfyLicenseContext>(),
            sp.GetRequiredService<IUmbfyEcosystemClient>() as IUmbfyAllowanceClient ?? new LocalUmbfyEcosystemClient()));

        builder.Services.TryAddSingleton<IUmbfyPackageUpdateService, CachedUmbfyPackageUpdateService>();
        AddLicenseContext(builder.Services);

        builder.Services.AddHttpClient(nameof(HttpUmbfyEcosystemClient));
        builder.Services
            .AddOptions<UmbfyHubPublicReportOptions>()
            .Bind(builder.Config.GetSection(UmbfyHubPublicReportOptions.SectionName));
        builder.Services.AddHttpClient(UmbfyPublicReportClient.HttpClientName);
        builder.Services.TryAddSingleton<IUmbfyPublicReportClient, UmbfyPublicReportClient>();
        builder.Services
            .AddOptions<UmbfyHubUsageStatisticsOptions>()
            .Bind(builder.Config.GetSection(UmbfyHubUsageStatisticsOptions.SectionName));
        builder.Services.AddHttpClient(UmbfyUsageStatisticsService.HttpClientName);
        builder.Services.TryAddSingleton<IUmbfyUsageConsentStore, KeyValueUmbfyUsageConsentStore>();
        builder.Services.TryAddSingleton<UmbfyUsageStatisticsService>();
        builder.Services.AddHostedService<UmbfyUsageStatisticsHostedService>();
        builder.Services.AddHostedService<UmbfyEcosystemRegistrationHostedService>();
        builder.Services.AddHostedService<UmbfyEcosystemSyncHostedService>();
        builder.Services.AddHostedService<UmbfyEcosystemHeartbeatHostedService>();

        builder.Services.AddUmbfyPackageDiagnosticsProvider<UmbfyHubDiagnosticsProvider>();
        builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, HubSectionAccessHandler>();
    }

    /// <summary>
    /// The Hub's licence context is the installation's licence authority: it replaces a package's stand-in
    /// (<see cref="IUmbfyFallbackLicenseContext"/>) whichever composer ran first, and leaves any other registration
    /// (a host's own context) alone.
    /// </summary>
    public static void AddLicenseContext(IServiceCollection services)
    {
        ServiceDescriptor? existing = services.LastOrDefault(d => d.ServiceType == typeof(IUmbfyLicenseContext));
        if (existing?.ImplementationType is { } type && typeof(IUmbfyFallbackLicenseContext).IsAssignableFrom(type))
        {
            services.RemoveAll<IUmbfyLicenseContext>();
        }

        services.TryAddSingleton<IUmbfyLicenseContext, CachedUmbfyLicenseContext>();
    }
}
