using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.StackExchangeRedis;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using UMBFY.Umbraco.Collaboration.Composers;
using UMBFY.Umbraco.Collaboration.Realtime;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class CollaborationDistributedRegistrationTests
{
    [Fact]
    public void Distributed_mode_does_not_replace_other_hub_lifetime_managers()
    {
        ServiceCollection services = new();
        services.AddLogging();
        CollaborationDistributedRegistration.AddCollaborationSignalR(services, Configuration(enabled: true));

        ServiceDescriptor own = Assert.Single(services, x => x.ServiceType == typeof(HubLifetimeManager<CollaborationHub>));
        Assert.NotNull(own.ImplementationFactory);
        Assert.Equal(ServiceLifetime.Singleton, own.Lifetime);

        using ServiceProvider provider = services.BuildServiceProvider();
        // Resolve the unrelated hub without starting a Redis client. Native preview must retain its own local manager.
        Assert.IsType<DefaultHubLifetimeManager<UnrelatedHub>>(provider.GetRequiredService<HubLifetimeManager<UnrelatedHub>>());
    }

    [Fact]
    public void Distributed_mode_preserves_host_configured_redis_manager_and_options()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSignalR().AddStackExchangeRedis("127.0.0.1:6379", options =>
        {
            options.Configuration.ChannelPrefix = RedisChannel.Literal("host-owned:");
        });
        ServiceDescriptor[] original = services.Where(x => x.ServiceType == typeof(HubLifetimeManager<>)).ToArray();
        Assert.Equal(typeof(RedisHubLifetimeManager<>), original[^1].ImplementationType);

        CollaborationDistributedRegistration.AddCollaborationSignalR(services, Configuration(enabled: true));

        Assert.Equal<ServiceDescriptor>(original, services.Where(x => x.ServiceType == typeof(HubLifetimeManager<>)));
        Assert.Single(services, x => x.ServiceType == typeof(HubLifetimeManager<CollaborationHub>));
        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.Equal(RedisChannel.Literal("host-owned:"), provider.GetRequiredService<IOptions<RedisOptions>>().Value.Configuration.ChannelPrefix);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Disabled_or_unconfigured_mode_leaves_default_manager(bool enabled, bool hasConnection)
    {
        ServiceCollection services = new();
        services.AddLogging();
        CollaborationDistributedRegistration.AddCollaborationSignalR(services, Configuration(enabled, hasConnection));
        Assert.DoesNotContain(services, x => x.ServiceType == typeof(HubLifetimeManager<CollaborationHub>));
        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.IsType<DefaultHubLifetimeManager<CollaborationHub>>(provider.GetRequiredService<HubLifetimeManager<CollaborationHub>>());
    }

    private static IConfiguration Configuration(bool enabled, bool hasConnection = true) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["UMBFY:Collaboration:Distributed:Enabled"] = enabled.ToString(),
            ["UMBFY:Collaboration:Distributed:ConnectionString"] = hasConnection ? "127.0.0.1:6379" : null,
            ["UMBFY:Collaboration:Distributed:KeyPrefix"] = "test-collaboration:"
        }).Build();

    private sealed class UnrelatedHub : Microsoft.AspNetCore.SignalR.Hub { }
}
