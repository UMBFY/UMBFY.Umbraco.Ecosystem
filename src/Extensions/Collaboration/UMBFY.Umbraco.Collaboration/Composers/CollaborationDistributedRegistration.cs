using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Infrastructure;
using UMBFY.Umbraco.Collaboration.Presence;

namespace UMBFY.Umbraco.Collaboration.Composers;

internal static class CollaborationDistributedRegistration
{
    public static void AddCollaborationPresenceStore(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton<ICollaborationRedisConnection, CollaborationRedisConnection>();
        services.TryAddSingleton<ICollaborationDistributedStatus>(sp =>
            sp.GetRequiredService<ICollaborationRedisConnection>());

        services.AddSingleton<IPresenceStore>(sp =>
        {
            DistributedCollaborationOptions distributed = sp.GetRequiredService<IOptions<DistributedCollaborationOptions>>().Value;
            if (!distributed.Enabled)
            {
                return ActivatorUtilities.CreateInstance<InMemoryPresenceStore>(sp);
            }

            string? connection = ResolveConnectionString(distributed, configuration);
            if (string.IsNullOrWhiteSpace(connection))
            {
                ILogger logger = sp.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("UMBFY.Umbraco.Collaboration.Distributed");
                logger.LogWarning(
                    "UMBFY Collaboration Distributed:Enabled is true but no Redis connection string was found. Falling back to in-memory presence.");
                return ActivatorUtilities.CreateInstance<InMemoryPresenceStore>(sp);
            }

            return ActivatorUtilities.CreateInstance<RedisPresenceStore>(sp);
        });
    }

    public static void AddCollaborationSignalR(IServiceCollection services, IConfiguration configuration)
    {
        ISignalRServerBuilder signalR = services.AddSignalR();

        DistributedCollaborationOptions distributed = configuration
            .GetSection(DistributedCollaborationOptions.SectionName)
            .Get<DistributedCollaborationOptions>() ?? new DistributedCollaborationOptions();

        if (!distributed.Enabled)
        {
            return;
        }

        string? connectionString = ResolveConnectionString(distributed, configuration);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return;
        }

        string prefix = string.IsNullOrWhiteSpace(distributed.InstanceName)
            ? distributed.KeyPrefix
            : distributed.InstanceName!;
        if (!prefix.EndsWith(":", StringComparison.Ordinal))
        {
            prefix += ":";
        }

        signalR.AddStackExchangeRedis(connectionString, options =>
        {
            options.Configuration.AbortOnConnectFail = false;
            options.Configuration.ChannelPrefix = RedisChannel.Literal(prefix + "signalr:");
        });
    }

    private static string? ResolveConnectionString(DistributedCollaborationOptions distributed, IConfiguration configuration)
    {
        if (!string.IsNullOrWhiteSpace(distributed.ConnectionString))
        {
            return distributed.ConnectionString.Trim();
        }

        if (!string.IsNullOrWhiteSpace(distributed.ConnectionStringName))
        {
            string? named = configuration.GetConnectionString(distributed.ConnectionStringName);
            if (!string.IsNullOrWhiteSpace(named))
            {
                return named.Trim();
            }
        }

        return null;
    }
}
