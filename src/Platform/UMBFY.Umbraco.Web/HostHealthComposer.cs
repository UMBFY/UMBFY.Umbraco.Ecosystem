using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.ApplicationBuilder;
using UmbracoRuntimeLevel = Umbraco.Cms.Core.RuntimeLevel;

namespace UMBFY.Umbraco.Web;

/// <summary>
/// <c>GET /healthz</c> for container health checks and load balancers: healthy only when Umbraco is
/// fully running (not installing, upgrading or failed to boot). Anonymous, and reports no detail.
/// </summary>
public sealed class HostHealthComposer : IComposer
{
    public const string Path = "/healthz";

    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.AddHealthChecks().AddCheck<UmbracoRuntimeHealthCheck>("umbraco-runtime");
        builder.Services.Configure<UmbracoPipelineOptions>(options => options.AddFilter(
            new UmbracoPipelineFilter("UMBFY.Health")
            {
                Endpoints = app => app.UseEndpoints(endpoints => endpoints.MapHealthChecks(Path, new HealthCheckOptions
                {
                    AllowCachingResponses = false,
                })),
            }));
    }
}

public sealed class UmbracoRuntimeHealthCheck : IHealthCheck
{
    private readonly IRuntimeState _runtimeState;

    public UmbracoRuntimeHealthCheck(IRuntimeState runtimeState) => _runtimeState = runtimeState;

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(_runtimeState.Level == UmbracoRuntimeLevel.Run
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy($"Umbraco runtime level is {_runtimeState.Level}."));
}
