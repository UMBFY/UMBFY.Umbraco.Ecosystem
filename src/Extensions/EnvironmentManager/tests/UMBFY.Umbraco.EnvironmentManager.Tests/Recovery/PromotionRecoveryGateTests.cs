using UMBFY.Umbraco.EnvironmentManager.Contracts;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Recovery;

public sealed class PromotionRecoveryGateTests
{
    private readonly PromotionRecoveryGate _gate = new();

    [Fact]
    public void Unauthorized_WhenMissingActor_Denied()
    {
        Assert.False(_gate.CanRecover(null, isAuthenticated: true, hasPermission: true, isAdmin: true));
        Assert.False(_gate.CanRecover("user", isAuthenticated: false, hasPermission: true, isAdmin: true));
    }

    [Fact]
    public void Unauthorized_WhenLacksRecoverPromotion_Denied()
    {
        Assert.False(_gate.CanRecover(
            "planner",
            isAuthenticated: true,
            hasPermission: false,
            isAdmin: false));
    }

    [Fact]
    public void Authorized_WhenHasRecoverPromotion_Allowed()
    {
        Assert.True(_gate.CanRecover(
            "recoverer",
            isAuthenticated: true,
            hasPermission: true,
            isAdmin: false));
    }

    [Fact]
    public void Authorized_WhenAdmin_Allowed()
    {
        Assert.True(_gate.CanRecover(
            "admin",
            isAuthenticated: true,
            hasPermission: false,
            isAdmin: true));
    }
}
