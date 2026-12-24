using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.HubConfiguration;
using UMBFY.Umbraco.MediaOrder.HubDiagnostics;
using UMBFY.Umbraco.MediaOrder.HubRegistration;
using UMBFY.Umbraco.MediaOrder.Import;
using UMBFY.Umbraco.MediaOrder.Indexing;
using UMBFY.Umbraco.MediaOrder.Integration;
using UMBFY.Umbraco.MediaOrder.Notifications;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Services;
using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.MediaOrder.Composers;

public sealed class MediaOrderComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services
            .AddOptions<MediaOrderOptions>()
            .Bind(builder.Config.GetSection(MediaOrderOptions.SectionName))
            .ValidateOnStart();

        builder.Services.AddSingleton<IValidateOptions<MediaOrderOptions>, MediaOrderOptionsValidator>();
        builder.Services.AddSingleton<UmbfyOptionsOverrideStore<MediaOrderOptions>>();
        builder.Services.AddSingleton<IConfigureOptions<MediaOrderOptions>, MediaOrderOptionsOverrideConfigurer>();
        builder.Services.AddSingleton<IMediaOrderModule, MediaOrderModule>();
        builder.Services.AddUmbfyPackage<MediaOrderUmbfyPackage>();
        builder.Services.AddUmbfyPackageConfigurationProvider<MediaOrderConfigurationProvider>();
        builder.Services.AddUmbfyPackageDiagnosticsProvider<MediaOrderDiagnosticsProvider>();
        builder.Services.AddSingleton<IMediaOrderConfigurationService, MediaOrderConfigurationService>();

        // Persistence schema + NPoco stores.
        builder.Services.AddSingleton<IMediaOrderSchemaInitializer, MediaOrderSchemaInitializer>();
        builder.Services.AddSingleton<IMediaMetadataStore, NPocoMediaMetadataStore>();
        builder.Services.AddSingleton<IMediaFavoriteStore, NPocoMediaFavoriteStore>();
        builder.Services.AddSingleton<IMediaSavedSearchStore, NPocoMediaSavedSearchStore>();
        builder.Services.AddSingleton<IMediaFolderPreferenceStore, NPocoMediaFolderPreferenceStore>();
        builder.Services.AddSingleton<IMediaOperationStore, NPocoMediaOperationStore>();
        builder.Services.AddSingleton<IMediaImportStore, NPocoMediaImportStore>();

        // Authorization.
        builder.Services.AddSingleton<IMediaOrderAuthorizationService, MediaOrderAuthorizationService>();

        // Content Guard usage integration is optional and soft; default to the Null adapter so the
        // package never fabricates usage data when Content Guard is not present.
        builder.Services.AddSingleton<IContentGuardUsageAdapter, NullContentGuardUsageAdapter>();

        // Domain services.
        builder.Services.AddSingleton<IMediaMetadataIndexService, MediaMetadataIndexService>();
        builder.Services.AddSingleton<IMediaQueryService, MediaQueryService>();
        builder.Services.AddSingleton<IMediaFavoritesService, MediaFavoritesService>();
        builder.Services.AddSingleton<IMediaSavedSearchService, MediaSavedSearchService>();
        builder.Services.AddSingleton<IMediaFolderPreferenceService, MediaFolderPreferenceService>();
        builder.Services.AddSingleton<IMediaBulkOperationService, MediaBulkOperationService>();
        builder.Services.AddSingleton<IMediaDuplicateService, MediaDuplicateService>();
        builder.Services.AddSingleton<IMediaUploadPolicy, MediaUploadPolicy>();
        builder.Services.AddSingleton<IMediaReplacementService, MediaReplacementService>();
        builder.Services.AddSingleton<IMediaInsightsService, MediaInsightsService>();
        builder.Services.AddSingleton<MediaOrderForegroundActivity>();
        builder.Services.AddSingleton<IMediaIndexMaintenanceService, MediaIndexMaintenanceService>();

        // Smart Folder Import: per-request (the tree reader caches media type lookups for one request only).
        builder.Services.AddTransient<IMediaImportTreeReader, UmbracoMediaImportTreeReader>();
        builder.Services.AddScoped<IMediaImportService, MediaImportService>();
        builder.Services.AddRecurringBackgroundJob<MediaOrderIndexJob>();

        // Keep the metadata index in sync with the media lifecycle.
        builder.AddNotificationAsyncHandler<MediaSavedNotification, MediaOrderMediaSavedNotificationHandler>();
        builder.AddNotificationAsyncHandler<MediaMovedNotification, MediaOrderMediaMovedNotificationHandler>();
        builder.AddNotificationAsyncHandler<MediaMovedToRecycleBinNotification, MediaOrderMediaMovedToRecycleBinNotificationHandler>();
        builder.AddNotificationAsyncHandler<MediaDeletedNotification, MediaOrderMediaDeletedNotificationHandler>();

        // The index job stands aside while content or media is being changed (see MediaOrderForegroundActivity).
        builder.AddNotificationHandler<ContentSavingNotification, MediaOrderForegroundActivityHandler>();
        builder.AddNotificationHandler<ContentPublishingNotification, MediaOrderForegroundActivityHandler>();
        builder.AddNotificationHandler<ContentUnpublishingNotification, MediaOrderForegroundActivityHandler>();
        builder.AddNotificationHandler<ContentMovingNotification, MediaOrderForegroundActivityHandler>();
        builder.AddNotificationHandler<ContentMovingToRecycleBinNotification, MediaOrderForegroundActivityHandler>();
        builder.AddNotificationHandler<ContentDeletingNotification, MediaOrderForegroundActivityHandler>();
        builder.AddNotificationHandler<MediaSavingNotification, MediaOrderForegroundActivityHandler>();
        builder.AddNotificationHandler<MediaMovingNotification, MediaOrderForegroundActivityHandler>();
        builder.AddNotificationHandler<MediaMovingToRecycleBinNotification, MediaOrderForegroundActivityHandler>();
        builder.AddNotificationHandler<MediaDeletingNotification, MediaOrderForegroundActivityHandler>();

        builder.Services.DecorateMediaListViewService();
    }
}
