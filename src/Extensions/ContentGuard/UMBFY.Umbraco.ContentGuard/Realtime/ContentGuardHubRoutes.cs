using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.ApplicationBuilder;
using Umbraco.Cms.Web.Common.Routing;

namespace UMBFY.Umbraco.ContentGuard.Realtime;

/// <summary>
/// Maps the Content Guard SignalR hub using Umbraco pipeline filters (v17/v18 compatible).
/// </summary>
public sealed class ContentGuardHubRoutes : IAreaRoutes
{
    private readonly IRuntimeState _runtimeState;

    public ContentGuardHubRoutes(IRuntimeState runtimeState)
    {
        _runtimeState = runtimeState;
    }

    public static string HubPath => ContentGuardConstants.HubPath;

    public void CreateRoutes(IEndpointRouteBuilder endpoints)
    {
        int level = (int)_runtimeState.Level;
        if (level - 2 > 2 && level != 100)
        {
            return;
        }

        endpoints.MapHub<ContentGuardHub>(HubPath);
    }

    public static void RegisterPipelineFilter(IServiceCollection services)
    {
        services.Configure<UmbracoPipelineOptions>(options =>
        {
            options.AddFilter(new UmbracoPipelineFilter(ContentGuardConstants.PackageId)
            {
                Endpoints = app =>
                {
                    app.UseEndpoints(endpoints =>
                    {
                        ContentGuardHubRoutes routes =
                            app.ApplicationServices.GetRequiredService<ContentGuardHubRoutes>();
                        routes.CreateRoutes(endpoints);
                    });
                },
            });
        });
    }
}
