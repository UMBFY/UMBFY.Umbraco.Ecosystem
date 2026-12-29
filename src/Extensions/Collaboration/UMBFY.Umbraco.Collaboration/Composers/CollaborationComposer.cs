using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Changes;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Conflicts;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.HubConfiguration;
using UMBFY.Umbraco.Collaboration.HubDiagnostics;
using UMBFY.Umbraco.Collaboration.Notifications;
using UMBFY.Umbraco.Collaboration.HubRegistration;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Realtime;
using UMBFY.Umbraco.Collaboration.Services;
using UMBFY.Umbraco.Collaboration.Teamwork;
using UMBFY.Umbraco.Collaboration.Teamwork.Persistence;
using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;

namespace UMBFY.Umbraco.Collaboration.Composers;

public sealed class CollaborationComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services
            .AddOptions<CollaborationOptions>()
            .Bind(builder.Config.GetSection(CollaborationOptions.SectionName));

        builder.Services.AddOptions<EditorialTaskReminderOptions>()
            .Bind(builder.Config.GetSection(EditorialTaskReminderOptions.SectionName));
        builder.Services.AddOptions<ActivityHistoryOptions>()
            .Bind(builder.Config.GetSection(ActivityHistoryOptions.SectionName));
        builder.Services.AddOptions<EditReservationOptions>()
            .Bind(builder.Config.GetSection(EditReservationOptions.SectionName));
        builder.Services.AddOptions<DiscussionNotificationRetentionOptions>()
            .Bind(builder.Config.GetSection(DiscussionNotificationRetentionOptions.SectionName));

        builder.Services
            .AddOptions<PresenceOptions>()
            .Bind(builder.Config.GetSection(PresenceOptions.SectionName))
            .Validate(options =>
            {
                try
                {
                    options.Validate();
                    return true;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }, "UMBFY Collaboration presence timing options are invalid.")
            .ValidateOnStart();

        builder.Services
            .AddOptions<DistributedCollaborationOptions>()
            .Bind(builder.Config.GetSection(DistributedCollaborationOptions.SectionName))
            .Validate(options =>
            {
                try
                {
                    options.Validate();
                    return true;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }, "UMBFY Collaboration distributed options are invalid.")
            .ValidateOnStart();

        builder.Services.AddSingleton<UmbfyOptionsOverrideStore<CollaborationOptions>>();
        builder.Services.AddSingleton<UmbfyOptionsOverrideStore<PresenceOptions>>();
        builder.Services.AddSingleton<UmbfyOptionsOverrideStore<DistributedCollaborationOptions>>();
        builder.Services.AddSingleton<UmbfyOptionsOverrideStore<CollaborationPrivacyOptions>>();
        builder.Services.AddSingleton<IConfigureOptions<CollaborationOptions>, CollaborationOptionsOverrideConfigurer>();
        builder.Services.AddSingleton<IConfigureOptions<PresenceOptions>, PresenceOptionsOverrideConfigurer>();
        builder.Services.AddSingleton<IConfigureOptions<DistributedCollaborationOptions>, DistributedCollaborationOptionsOverrideConfigurer>();
        builder.Services.AddSingleton<IConfigureOptions<CollaborationPrivacyOptions>, CollaborationPrivacyOptionsOverrideConfigurer>();

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ICollaborationModule, CollaborationModule>();
        builder.Services.AddUmbfyPackage<CollaborationUmbfyPackage>();
        builder.Services.AddUmbfyPackageConfigurationProvider<CollaborationConfigurationProvider>();
        builder.Services.AddUmbfyPackageDiagnosticsProvider<CollaborationDiagnosticsProvider>();
        builder.Services.AddSingleton<ICollaborationResourceDisplayNameLookup, UmbracoCollaborationResourceDisplayNameLookup>();
        builder.Services.AddSingleton<ICollaborationResourceAuthorizationService, UmbracoCollaborationResourceAuthorizationService>();
        builder.Services.AddSingleton<ICollaborationResourceResolver, CollaborationResourceResolver>();
        builder.Services.AddSingleton<ICollaborationSessionService, CollaborationSessionService>();
        builder.Services.AddSingleton<IDiscussionResourceAccess, UmbracoDiscussionResourceAccess>();
        builder.Services.AddSingleton<IDiscussionPropertyAccess, UmbracoDiscussionPropertyAccess>();
        builder.Services.AddSingleton<IDiscussionStore, NPocoDiscussionStore>();
        builder.Services.AddSingleton<IEditorialTaskStore, NPocoDiscussionStore>();
        builder.Services.AddSingleton<IDiscussionCatalogStore, NPocoDiscussionStore>();
        builder.Services.AddSingleton<IDiscussionCleanupStore, NPocoDiscussionStore>();
        builder.Services.AddSingleton<IDiscussionInboxStore, NPocoDiscussionInboxStore>();
        builder.Services.AddSingleton<IDiscussionNotificationPreferencesStore, NPocoDiscussionNotificationPreferencesStore>();
        builder.Services.AddSingleton<IDiscussionNotificationRetentionStore, NPocoDiscussionNotificationRetentionStore>();
        builder.Services.AddSingleton<DiscussionNotificationRetentionSettings>();
        builder.Services.AddSingleton<EditReservationSettings>();
        builder.Services.AddSingleton<ActivityHistorySettings>();
        builder.Services.AddSingleton<ActivityHistoryRecorder>();
        builder.Services.AddSingleton<ActivityHistoryStore>();
        builder.Services.AddHostedService<ActivityHistoryWorker>();
        builder.Services.AddSingleton<IEditReservationStore, NPocoEditReservationStore>();
        builder.Services.AddSingleton<IEditorialTaskReminderStore, NPocoEditorialTaskReminderStore>();
        builder.Services.AddSingleton<EditorialTaskReminderProcessor>();
        builder.Services.AddSingleton<IDiscussionInboxInvalidation, SignalRDiscussionInboxInvalidation>();
        builder.Services.AddSingleton<IDiscussionMentionDirectory, UmbracoDiscussionMentionDirectory>();
        CollaborationDistributedRegistration.AddCollaborationPresenceStore(builder.Services, builder.Config);
        builder.Services.AddSingleton<IPresenceService, PresenceService>();
        builder.Services.AddSingleton<IResourcePresenceService, ResourcePresenceService>();
        builder.Services.AddSingleton<IEditingAwarenessService, EditingAwarenessService>();
        builder.Services.AddSingleton<IChangeNotificationCoalescer, ChangeNotificationCoalescer>();
        builder.Services.AddSingleton<ICollaborationResourceRevisionResolver, UmbracoCollaborationResourceRevisionResolver>();
        builder.Services.AddSingleton<IConflictDetectionService, ConflictDetectionService>();
        builder.Services.AddSingleton<IChangeNotificationService, ChangeNotificationService>();
        builder.Services.AddSingleton<ICollaborationChangeActorResolver, UmbracoCollaborationChangeActorResolver>();
        builder.Services.AddSingleton<ICollaborationHubThrottle, CollaborationHubThrottle>();
        builder.Services.AddSingleton<IPresenceChangePublisher, SignalRPresenceChangePublisher>();
        builder.Services.AddSingleton<IResourcePresenceChangePublisher, SignalRResourcePresenceChangePublisher>();
        builder.Services.AddSingleton<IEditingAwarenessChangePublisher, SignalREditingAwarenessChangePublisher>();
        builder.Services.AddSingleton<IChangeNotificationPublisher, SignalRChangeNotificationPublisher>();
        builder.Services.AddSingleton<IConflictChangePublisher, SignalRConflictChangePublisher>();
        builder.Services.AddSingleton<ICollaborationRealtimeTransport, SignalRCollaborationRealtimeTransport>();
        builder.Services.AddSingleton<CollaborationHubRoutes>();
        builder.Services.AddHostedService<PresenceCleanupHostedService>();
        builder.Services.AddHostedService<EditorialTaskReminderHostedService>();
        builder.Services.AddHostedService<DiscussionNotificationRetentionHostedService>();
        builder.Services.AddHostedService<EditReservationCleanupService>();
        CollaborationHubRoutes.RegisterPipelineFilter(builder.Services);
        CollaborationDistributedRegistration.AddCollaborationSignalR(builder.Services, builder.Config);

        builder.Services
            .AddOptions<CollaborationPrivacyOptions>()
            .Bind(builder.Config.GetSection(CollaborationPrivacyOptions.SectionName));

        builder.AddNotificationAsyncHandler<ContentSavedNotification, CollaborationContentSavedNotificationHandler>();
        builder.AddNotificationAsyncHandler<ContentPublishedNotification, CollaborationContentPublishedNotificationHandler>();
        builder.AddNotificationAsyncHandler<MediaSavedNotification, CollaborationMediaSavedNotificationHandler>();
        builder.AddNotificationAsyncHandler<ContentSavedNotification, ActivityHistoryNotificationHandler>();
        builder.AddNotificationAsyncHandler<ContentPublishedNotification, ActivityHistoryNotificationHandler>();
        builder.AddNotificationAsyncHandler<ContentUnpublishedNotification, ActivityHistoryNotificationHandler>();
        builder.AddNotificationAsyncHandler<MediaSavedNotification, ActivityHistoryNotificationHandler>();
        builder.AddNotificationHandler<ContentDeletedNotification, DiscussionCleanupNotificationHandler>();
        builder.AddNotificationHandler<MediaDeletedNotification, DiscussionCleanupNotificationHandler>();
    }
}
