using UMBFY.Umbraco.EnvironmentManager.Contracts;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Execution;

public sealed class PromotionExecutionGateTests
{
    private readonly PromotionExecutionGate _gate = new();

    [Fact]
    public void Unauthorized_WhenMissingActor_Denied()
    {
        Assert.False(_gate.CanExecute(null, isAuthenticated: true, hasExecutePromotionPermission: true, isAdmin: true));
        Assert.False(_gate.CanExecute("user", isAuthenticated: false, hasExecutePromotionPermission: true, isAdmin: true));
    }

    [Fact]
    public void Unauthorized_WhenLacksExecutePromotion_Denied()
    {
        Assert.False(_gate.CanExecute(
            "planner",
            isAuthenticated: true,
            hasExecutePromotionPermission: false,
            isAdmin: false));
    }

    [Fact]
    public void Authorized_WhenHasExecutePromotion_Allowed()
    {
        Assert.True(_gate.CanExecute(
            "executor",
            isAuthenticated: true,
            hasExecutePromotionPermission: true,
            isAdmin: false));
    }

    [Fact]
    public void Authorized_WhenAdmin_Allowed()
    {
        Assert.True(_gate.CanExecute(
            "admin",
            isAuthenticated: true,
            hasExecutePromotionPermission: false,
            isAdmin: true));
    }
}
