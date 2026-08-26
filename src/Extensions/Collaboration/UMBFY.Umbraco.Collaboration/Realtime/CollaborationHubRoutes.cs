using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.ApplicationBuilder;
using Umbraco.Cms.Web.Common.Routing;

namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// Maps the Collaboration SignalR hub using Umbraco pipeline filters (v17/v18 compatible).
/// </summary>
public sealed class CollaborationHubRoutes : IAreaRoutes
{
    private readonly IRuntimeState _runtimeState;

    public CollaborationHubRoutes(IRuntimeState runtimeState)
    {
        _runtimeState = runtimeState;
    }

    public static string HubPath => CollaborationConstants.HubPath;

    public void CreateRoutes(IEndpointRouteBuilder endpoints)
    {
        // Match Umbraco PreviewRoutes gating: Install/Upgrade/Upgrading and Run(100).
        int level = (int)_runtimeState.Level;
        if (level - 2 > 2 && level != 100)
        {
            return;
        }

        endpoints.MapHub<CollaborationHub>(HubPath);
    }

    public static void RegisterPipelineFilter(IServiceCollection services)
    {
        services.Configure<UmbracoPipelineOptions>(options =>
        {
            options.AddFilter(new UmbracoPipelineFilter(CollaborationConstants.PackageId)
            {
                // Umbraco 17 exposes Endpoints (IApplicationBuilder). Umbraco 18 also supports this.
                Endpoints = app =>
                {
                    app.UseEndpoints(endpoints =>
                    {
                        CollaborationHubRoutes routes = app.ApplicationServices.GetRequiredService<CollaborationHubRoutes>();
                        routes.CreateRoutes(endpoints);
                    });
                },
            });
        });
    }
}
