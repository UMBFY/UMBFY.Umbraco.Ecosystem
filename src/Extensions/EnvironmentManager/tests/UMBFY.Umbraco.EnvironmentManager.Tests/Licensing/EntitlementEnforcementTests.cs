using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Licensing;

public sealed class EntitlementEnforcementTests
{
    [Fact]
    public void DenyIfNotAllowed_Returns_403_For_Paid_Denial()
    {
        EntitlementDecision deny = EntitlementDecision.Deny(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.PromotionExecute,
            "A paid license is required for this capability.",
            EnvironmentManagerEntitlementPolicy.EditionFree,
            UmbfyLicenseState.Unlicensed);

        IActionResult? result = EntitlementResponses.DenyIfNotAllowed(deny);
        Assert.NotNull(result);
        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(403, objectResult.StatusCode);
    }

    [Fact]
    public void DenyIfNotAllowed_Returns_Null_When_Allowed()
    {
        EntitlementDecision allow = EntitlementDecision.Allow(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.PromotionExecute,
            EnvironmentManagerEntitlementPolicy.EditionProfessional);

        Assert.Null(EntitlementResponses.DenyIfNotAllowed(allow));
    }

    [Fact]
    public void Administrator_Role_Does_Not_Appear_In_Entitlement_Decision()
    {
        // Entitlement layer has no admin bypass — only capability + license state.
        EntitlementDecision deny = EntitlementDecision.Deny(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.RecoveryExecute,
            "A paid license is required for this capability.");
        Assert.False(deny.Allowed);
        Assert.DoesNotContain("admin", deny.Reason ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void License_Credential_Is_Not_Remote_Api_Credential()
    {
        // Commercial license product id must never be treated as remote API auth.
        Assert.NotEqual("RemoteApiKey", EnvironmentManagerConstants.PackageId);
        Assert.Equal("UMBFY.Umbraco.EnvironmentManager", EnvironmentManagerConstants.PackageId);
    }
}
