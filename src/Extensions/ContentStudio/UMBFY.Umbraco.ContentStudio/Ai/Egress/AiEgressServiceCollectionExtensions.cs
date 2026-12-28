using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace UMBFY.Umbraco.ContentStudio.Ai.Egress;

internal static class AiEgressServiceCollectionExtensions
{
    /// <summary>
    /// Registers the named AI egress pipeline. Handler order (outer to inner): policy validation, same-host redirects,
    /// response-size limit, then a <see cref="SocketsHttpHandler"/> whose connect callback validates resolved addresses.
    /// Proxies are disabled so the connect-time address check always sees the real destination.
    /// </summary>
    public static IServiceCollection AddContentStudioAiEgress(this IServiceCollection services)
    {
        // Composition may run more than once; a second AddHttpClient call would stack duplicate handlers.
        if (services.Any(d => d.ServiceType == typeof(AiEgressRegistrationMarker)))
            return services;
        services.AddSingleton<AiEgressRegistrationMarker>();

        services.TryAddSingleton<AiOutboundEndpointValidator>();
        services.TryAddSingleton<AiEgressConnectionGuard>();
        services.TryAddSingleton<IAiOutboundHttpGateway, AiOutboundHttpGateway>();

        services
            .AddHttpClient(ContentStudioAiConstants.EgressHttpClientName, (sp, client) =>
            {
                ContentStudioAiOptions options = sp.GetRequiredService<IOptionsMonitor<ContentStudioAiOptions>>().CurrentValue;
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.RequestTimeoutSeconds, 1, 300));
                client.MaxResponseContentBufferSize = Math.Max(1, options.MaxResponseBytes);
            })
            .ConfigurePrimaryHttpMessageHandler(sp => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false,
                UseCookies = false,
                AutomaticDecompression = DecompressionMethods.None,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                ConnectTimeout = TimeSpan.FromSeconds(10),
                ConnectCallback = sp.GetRequiredService<AiEgressConnectionGuard>().ConnectAsync,
            })
            .AddHttpMessageHandler(sp => new AiEgressPolicyHandler(sp.GetRequiredService<AiOutboundEndpointValidator>()))
            .AddHttpMessageHandler(_ => new AiSameHostRedirectHandler())
            .AddHttpMessageHandler(sp => new AiResponseSizeLimitHandler(
                sp.GetRequiredService<IOptionsMonitor<ContentStudioAiOptions>>().CurrentValue.MaxResponseBytes));

        return services;
    }
}

internal sealed class AiEgressRegistrationMarker;
