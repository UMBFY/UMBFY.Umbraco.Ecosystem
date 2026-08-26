using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Realtime;
using UMBFY.Umbraco.Collaboration.Services;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace UMBFY.Umbraco.Collaboration.Composers;

public sealed class CollaborationComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services
            .AddOptions<CollaborationOptions>()
            .Bind(builder.Config.GetSection(CollaborationOptions.SectionName));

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

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ICollaborationModule, CollaborationModule>();
        builder.Services.AddSingleton<ICollaborationResourceDisplayNameLookup, UmbracoCollaborationResourceDisplayNameLookup>();
        builder.Services.AddSingleton<ICollaborationResourceResolver, CollaborationResourceResolver>();
        builder.Services.AddSingleton<ICollaborationSessionService, CollaborationSessionService>();
        builder.Services.AddSingleton<IPresenceStore, InMemoryPresenceStore>();
        builder.Services.AddSingleton<IPresenceService, PresenceService>();
        builder.Services.AddSingleton<IResourcePresenceService, ResourcePresenceService>();
        builder.Services.AddSingleton<IEditingAwarenessService, EditingAwarenessService>();
        builder.Services.AddSingleton<IPresenceChangePublisher, SignalRPresenceChangePublisher>();
        builder.Services.AddSingleton<IResourcePresenceChangePublisher, SignalRResourcePresenceChangePublisher>();
        builder.Services.AddSingleton<IEditingAwarenessChangePublisher, SignalREditingAwarenessChangePublisher>();
        builder.Services.AddSingleton<ICollaborationRealtimeTransport, SignalRCollaborationRealtimeTransport>();
        builder.Services.AddSingleton<CollaborationHubRoutes>();
        builder.Services.AddHostedService<PresenceCleanupHostedService>();
        CollaborationHubRoutes.RegisterPipelineFilter(builder.Services);
        builder.Services.AddSignalR();
    }
}
