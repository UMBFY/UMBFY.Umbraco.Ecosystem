using UMBFY.Umbraco.EnvironmentManager.Contracts;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Verification;

public sealed class PromotionVerificationGateTests
{
    private readonly PromotionVerificationGate _gate = new();

    [Fact]
    public void Unauthorized_WhenMissingActor_Denied()
    {
        Assert.False(_gate.CanVerify(null, isAuthenticated: true, hasVerifyPromotionPermission: true, isAdmin: true));
        Assert.False(_gate.CanVerify("user", isAuthenticated: false, hasVerifyPromotionPermission: true, isAdmin: true));
    }

    [Fact]
    public void Unauthorized_WhenLacksVerifyPromotion_Denied()
    {
        Assert.False(_gate.CanVerify(
            "planner",
            isAuthenticated: true,
            hasVerifyPromotionPermission: false,
            isAdmin: false));
    }

    [Fact]
    public void Authorized_WhenHasVerifyPromotion_Allowed()
    {
        Assert.True(_gate.CanVerify(
            "verifier",
            isAuthenticated: true,
            hasVerifyPromotionPermission: true,
            isAdmin: false));
    }

    [Fact]
    public void Authorized_WhenAdmin_Allowed()
    {
        Assert.True(_gate.CanVerify(
            "admin",
            isAuthenticated: true,
            hasVerifyPromotionPermission: false,
            isAdmin: true));
    }
}
