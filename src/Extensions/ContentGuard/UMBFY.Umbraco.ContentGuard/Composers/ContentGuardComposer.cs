using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Notifications;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;
using UMBFY.Umbraco.ContentGuard.Dependencies.References;
using UMBFY.Umbraco.ContentGuard.Dependencies.References.Providers;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.ContentHealth;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.Impact;
using UMBFY.Umbraco.ContentGuard.HubConfiguration;
using UMBFY.Umbraco.ContentGuard.HubDiagnostics;
using UMBFY.Umbraco.ContentGuard.HubRegistration;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.PublishGuard;
using UMBFY.Umbraco.ContentGuard.Realtime;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.ContentGuard.Composers;

public sealed class ContentGuardComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services
            .AddOptions<ContentGuardOptions>()
            .Bind(builder.Config.GetSection(ContentGuardOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<ContentGuardOptions>, ContentGuardOptionsValidator>();
        builder.Services.AddSingleton<UmbfyOptionsOverrideStore<ContentGuardOptions>>();
        builder.Services.AddSingleton<IConfigureOptions<ContentGuardOptions>, ContentGuardOptionsOverrideConfigurer>();

        builder.Services.AddSingleton<IContentGuardModule, ContentGuardModule>();
        builder.Services.AddSingleton<IContentGuardLicenseGate, ContentGuardLicenseGate>();
        builder.Services.AddSingleton<IContentGuardEntitlements, ContentGuardEntitlements>();
        builder.Services.AddSingleton<IContentGuardEffectivePolicy, ContentGuardEffectivePolicy>();
        builder.Services.AddUmbfyPackage<ContentGuardUmbfyPackage>();
        builder.Services.AddUmbfyPackageConfigurationProvider<ContentGuardConfigurationProvider>();
        builder.Services.AddUmbfyPackageDiagnosticsProvider<ContentGuardDiagnosticsProvider>();

        builder.Services.AddSingleton<TraversalLimits>();
        builder.Services.AddSingleton<IElementPropertySchema, UmbracoElementPropertySchema>();
        builder.Services.AddSingleton<IContentDependencyScanner, ContentPickerScanner>();
        builder.Services.AddSingleton<IContentDependencyScanner, MultiNodeTreePickerScanner>();
        builder.Services.AddSingleton<IContentDependencyScanner, MultiUrlPickerScanner>();
        builder.Services.AddSingleton<IContentDependencyScanner, MediaPickerScanner>();
        builder.Services.AddSingleton<IContentDependencyScanner, BlockListScanner>();
        builder.Services.AddSingleton<IContentDependencyScanner, BlockGridScanner>();
        builder.Services.AddSingleton<IContentDependencyScanner, RichTextScanner>();
        builder.Services.AddOptions<ContentGuardReferenceOptions>()
            .Bind(builder.Config.GetSection(ContentGuardReferenceOptions.SectionName));
        builder.Services.AddSingleton<IReferenceTargetCatalog, UmbracoReferenceTargetCatalog>();
        builder.Services.AddSingleton<IContentGuardReferenceResolver, ContentGuardReferenceResolver>();
        builder.Services.AddSingleton<IContentGuardReferenceProvider, BuiltInScannerReferenceProvider>();
        builder.Services.AddSingleton<IContentGuardReferenceProvider, GenericJsonReferenceProvider>();
        builder.Services.AddSingleton<IContentGuardReferenceProvider, GenericStringReferenceProvider>();
        builder.Services.AddSingleton<IContentGuardReferenceProviderRegistry, ContentGuardReferenceProviderRegistry>();
        builder.Services.AddSingleton<IContentGuardReferencePipeline, ContentGuardReferencePipeline>();
        builder.Services.AddSingleton<IDependencyEngine, DependencyEngine>();

        builder.Services.AddSingleton<IDependencyIndexStore, NPocoDependencyIndexStore>();
        builder.Services.AddSingleton<IContentGuardUmbracoHostReadiness, ContentGuardUmbracoHostReadiness>();
        builder.Services.AddSingleton<IContentGuardIndexSchemaInitializer, ContentGuardIndexSchemaInitializer>();
        builder.Services.AddSingleton<IContentGuardIndexBootstrap, ContentGuardIndexBootstrap>();
        builder.Services.AddSingleton<IContentGuardIndexBootstrapScheduler, ContentGuardIndexBootstrapScheduler>();
        builder.Services.AddSingleton<IContentGuardIndexAdminAccess, ContentGuardIndexAdminAccess>();
        builder.Services.AddSingleton<IContentGuardIndexRebuildCoordinator, ContentGuardIndexRebuildCoordinator>();
        builder.Services.AddSingleton<IDependencyIndexContentEnumerator, UmbracoDependencyIndexContentEnumerator>();
        builder.Services.AddSingleton<IContentGuardIndexableSiteProbe, UmbracoContentGuardIndexableSiteProbe>();
        builder.Services.AddSingleton<IDependencyIndex, DependencyIndex>();

        builder.Services.AddSingleton<IWhereUsedAuthorizationService, WhereUsedAuthorizationService>();
        builder.Services.AddSingleton<IContentStateAccessor, UmbracoContentStateAccessor>();
        builder.Services.AddSingleton<IWhereUsedSourceResolver, WhereUsedSourceResolver>();
        builder.Services.AddSingleton<IWhereUsedService, WhereUsedService>();

        builder.Services.AddSingleton<IContentGuardPolicyEvaluator, ContentGuardPolicyEvaluator>();
        builder.Services.AddSingleton<ISafeDeleteImpactQuery, SafeDeleteImpactQuery>();
        builder.Services.AddSingleton<ISafeDeleteConfirmationStore, MemorySafeDeleteConfirmationStore>();
        builder.Services.AddSingleton<ISafeDeleteService, SafeDeleteService>();
        builder.Services.AddSingleton<SafeDeleteLifecycleGuard>();
        builder.Services.AddSingleton<IDependencyTargetStateResolver, DependencyTargetStateResolver>();
        builder.Services.AddSingleton<IDependencyCultureValidator, DependencyCultureValidator>();
        builder.Services.AddSingleton<IDependencyLanguageFallbackMap, DependencyLanguageFallbackMap>();
        builder.Services.AddSingleton<IDependencyFindingEvaluator, DependencyFindingEvaluator>();
        builder.Services.AddSingleton<IPublishGuardService, PublishGuardService>();
        builder.Services.AddSingleton<PublishGuardLifecycleGuard>();
        builder.Services.AddSingleton<IContentHealthService, ContentHealthService>();
        builder.Services.AddSingleton<IDependencyImpactRiskClassifier, DependencyImpactRiskClassifier>();
        builder.Services.AddSingleton<IDependencyImpactService, DependencyImpactService>();

        builder.Services.AddSignalR();
        builder.Services.AddSingleton<IContentGuardInvalidationPublisher, SignalRContentGuardInvalidationPublisher>();
        builder.Services.AddSingleton<ContentGuardHubRoutes>();
        ContentGuardHubRoutes.RegisterPipelineFilter(builder.Services);

        builder.AddNotificationAsyncHandler<ContentSavedNotification, ContentGuardContentSavedIndexHandler>();
        builder.AddNotificationAsyncHandler<MediaSavedNotification, ContentGuardMediaSavedIndexHandler>();
        builder.AddNotificationAsyncHandler<ContentMovedToRecycleBinNotification, ContentGuardContentMovedToRecycleBinIndexHandler>();
        builder.AddNotificationAsyncHandler<ContentDeletedNotification, ContentGuardContentDeletedIndexHandler>();
        builder.AddNotificationAsyncHandler<MediaDeletedNotification, ContentGuardMediaDeletedIndexHandler>();
        builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, ContentGuardIndexBootstrapHandler>();
        builder.AddNotificationAsyncHandler<UnattendedInstallNotification, ContentGuardIndexBootstrapHandler>();

        builder.AddNotificationAsyncHandler<ContentMovingToRecycleBinNotification, SafeDeleteContentMovingToRecycleBinHandler>();
        builder.AddNotificationAsyncHandler<ContentDeletingNotification, SafeDeleteContentDeletingHandler>();
        builder.AddNotificationAsyncHandler<MediaMovingToRecycleBinNotification, SafeDeleteMediaMovingToRecycleBinHandler>();
        builder.AddNotificationAsyncHandler<MediaDeletingNotification, SafeDeleteMediaDeletingHandler>();

        builder.AddNotificationAsyncHandler<ContentPublishingNotification, PublishGuardContentPublishingHandler>();
        builder.AddNotificationAsyncHandler<ContentSendingToPublishNotification, PublishGuardContentSendingToPublishHandler>();
    }
}
