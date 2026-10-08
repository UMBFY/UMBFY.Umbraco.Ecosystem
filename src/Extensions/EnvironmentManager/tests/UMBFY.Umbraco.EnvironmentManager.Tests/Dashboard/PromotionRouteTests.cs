using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Dashboard;

public sealed class PromotionRouteTests
{
    [Fact]
    public async Task UpsertRoute_SelfPromotion_Denied()
    {
        var registry = new InMemoryEnvironmentRegistry();
        Guid id = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
        await registry.RegisterAsync(
            new EnvironmentRegistrationRequest("A", EnvironmentType.Staging, null, true, id, AuthenticationType.None, null),
            EnvironmentConnectionState.Empty,
            "test");

        var service = new PromotionRouteService(new InMemoryPromotionRouteStore(), registry);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpsertRouteAsync(id, id, isEnabled: true, actor: "test"));
    }

    [Fact]
    public async Task ValidateRoute_ZeroRoutes_AllowsNonSelf()
    {
        var registry = new InMemoryEnvironmentRegistry();
        Guid a = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
        Guid b = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbb1");
        await Seed(registry, a, "A");
        await Seed(registry, b, "B");

        var service = new PromotionRouteService(new InMemoryPromotionRouteStore(), registry);
        PromotionRouteValidation result = await service.ValidateRouteAsync(a, b);

        Assert.True(result.IsAllowed);
        Assert.Equal(PromotionRouteValidationStatus.Allowed, result.Status);
    }

    [Fact]
    public async Task ValidateRoute_SelfPromotion_AlwaysDenied()
    {
        var service = new PromotionRouteService(new InMemoryPromotionRouteStore(), new InMemoryEnvironmentRegistry());
        Guid id = Guid.NewGuid();
        PromotionRouteValidation result = await service.ValidateRouteAsync(id, id);
        Assert.False(result.IsAllowed);
        Assert.Equal(PromotionRouteValidationStatus.DeniedSelfPromotion, result.Status);
    }

    [Fact]
    public async Task UpsertAndList_Roundtrip()
    {
        var registry = new InMemoryEnvironmentRegistry();
        Guid a = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaa1");
        Guid b = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbb1");
        await Seed(registry, a, "A");
        await Seed(registry, b, "B");

        var service = new PromotionRouteService(new InMemoryPromotionRouteStore(), registry);
        PromotionRoute created = await service.UpsertRouteAsync(a, b, isEnabled: true, actor: "alice");
        IReadOnlyList<PromotionRoute> listed = await service.ListRoutesAsync();

        Assert.Single(listed);
        Assert.Equal(created.Id, listed[0].Id);
        Assert.Equal(a, listed[0].SourceEnvironmentId);
        Assert.Equal(b, listed[0].TargetEnvironmentId);
    }

    private static Task Seed(InMemoryEnvironmentRegistry registry, Guid id, string name) =>
        registry.RegisterAsync(
            new EnvironmentRegistrationRequest(name, EnvironmentType.Staging, null, true, id, AuthenticationType.None, null),
            EnvironmentConnectionState.Empty,
            "test");
}
