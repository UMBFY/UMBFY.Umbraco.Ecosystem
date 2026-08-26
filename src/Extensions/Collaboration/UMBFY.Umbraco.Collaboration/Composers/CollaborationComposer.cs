using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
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

        builder.Services.AddSingleton<ICollaborationModule, CollaborationModule>();
        builder.Services.AddSingleton<ICollaborationResourceResolver, CollaborationResourceResolver>();
        builder.Services.AddSingleton<ICollaborationSessionService, CollaborationSessionService>();
        builder.Services.AddSingleton<IPresenceStore, NullPresenceStore>();
        builder.Services.AddSingleton<IPresenceService, NullPresenceService>();
        builder.Services.AddSingleton<ICollaborationRealtimeTransport, SignalRCollaborationRealtimeTransport>();
        builder.Services.AddSingleton<CollaborationHubRoutes>();
        CollaborationHubRoutes.RegisterPipelineFilter(builder.Services);
        builder.Services.AddSignalR();
    }
}
