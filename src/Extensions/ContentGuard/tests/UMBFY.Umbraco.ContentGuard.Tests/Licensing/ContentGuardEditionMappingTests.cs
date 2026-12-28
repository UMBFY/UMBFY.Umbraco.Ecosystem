using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.Shared.Licensing;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Licensing;

/// <summary>
/// A connected portal licence arrives from the Hub licence context with PlanName and Capabilities
/// populated and Edition left empty. Reading Edition alone resolved every paying customer to Free.
///
/// The existing entitlement fixture set Edition and PlanName together, so it could not see this;
/// these cases deliberately build the licence the way production does.
/// </summary>
public sealed class ContentGuardEditionMappingTests
{
    private static ContentGuardEntitlements For(UmbfyLicenseInfo license) =>
        new(new FixedGate(license), NullLogger<ContentGuardEntitlements>.Instance);

    /// <summary>A usable portal licence exactly as the Hub context yields it: no Edition.</summary>
    private static UmbfyLicenseInfo PortalLicence(string planName, IReadOnlyList<string>? capabilities = null) =>
        new()
        {
            PackageId = ContentGuardConstants.PackageId,
            State = UmbfyLicenseState.Active,
            IsUsable = true,
            Edition = null,
            PlanName = planName,
            Capabilities = capabilities,
        };

    [Theory]
    [InlineData("Professional")]
    [InlineData("Content Guard Professional")]
    public async Task ProfessionalPlanWithoutEdition_UnlocksPublishGuard(string planName)
    {
        var entitlements = For(PortalLicence(planName));

        var decision = await entitlements.EvaluateAsync(ContentGuardCapabilities.PublishGuard);

        Assert.True(decision.Granted);
        Assert.Equal(ContentGuardEntitlementPolicy.EditionProfessional, decision.Edition);
    }

    [Fact]
    public async Task ProfessionalPlanWithoutEdition_UnlocksSafeDeleteEnforcement()
    {
        var entitlements = For(PortalLicence("Professional"));

        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.SafeDeleteEnforce));
    }

    [Fact]
    public async Task AgencyPlanWithoutEdition_UnlocksMultilingualValidation()
    {
        var entitlements = For(PortalLicence("Agency"));

        var decision = await entitlements.EvaluateAsync(ContentGuardCapabilities.MultilingualValidation);

        Assert.True(decision.Granted);
        Assert.Equal(ContentGuardEntitlementPolicy.EditionAgency, decision.Edition);
    }

    [Fact]
    public async Task ProfessionalPlan_DoesNotReachAgencyFeatures()
    {
        var entitlements = For(PortalLicence("Professional"));

        Assert.False(await entitlements.IsGrantedAsync(ContentGuardCapabilities.MultilingualValidation));
    }

    [Fact]
    public async Task PortalCapabilityList_IsHonouredOverTheEditionMatrix()
    {
        // The portal granted one paid capability explicitly on an otherwise Free plan.
        var entitlements = For(PortalLicence("Free", [ContentGuardCapabilities.ContentHealth]));

        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.ContentHealth));
        Assert.False(await entitlements.IsGrantedAsync(ContentGuardCapabilities.PublishGuard));
    }

    [Fact]
    public async Task FreeCapabilities_SurviveACapabilityListThatOmitsThem()
    {
        var entitlements = For(PortalLicence("Professional", [ContentGuardCapabilities.PublishGuard]));

        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.WhereUsed));
        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.SafeDeleteWarn));
    }

    // ---- licensing still never invents paid access ----

    [Fact]
    public async Task UnusableLicence_WithProfessionalPlan_StaysFree()
    {
        var licence = new UmbfyLicenseInfo
        {
            PackageId = ContentGuardConstants.PackageId,
            State = UmbfyLicenseState.Expired,
            IsUsable = false,
            PlanName = "Professional",
            Capabilities = [ContentGuardCapabilities.PublishGuard],
        };

        var decision = await For(licence).EvaluateAsync(ContentGuardCapabilities.PublishGuard);

        Assert.False(decision.Granted);
        Assert.Equal(ContentGuardEntitlementPolicy.EditionFree, decision.Edition);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData(null, "Starter")]
    [InlineData(null, "Something we have never shipped")]
    [InlineData(null, "professional-trial")]
    [InlineData(null, "Promo")]
    [InlineData(null, "Project")]
    public void UnknownOrMissingPlan_NormalizesToFree(string? edition, string? planName) =>
        Assert.Equal(
            ContentGuardEntitlementPolicy.EditionFree,
            ContentGuardEntitlementPolicy.NormalizeEdition(edition, planName));

    [Fact]
    public void ExplicitEdition_WinsOverPlanName() =>
        Assert.Equal(
            ContentGuardEntitlementPolicy.EditionAgency,
            ContentGuardEntitlementPolicy.NormalizeEdition("Agency", "Professional"));

    [Fact]
    public void EnterpriseIsMatchedBeforeAgency() =>
        Assert.Equal(
            ContentGuardEntitlementPolicy.EditionEnterprise,
            ContentGuardEntitlementPolicy.NormalizeEdition(null, "Agency Enterprise"));

    private sealed class FixedGate : IContentGuardLicenseGate
    {
        private readonly UmbfyLicenseInfo _license;

        public FixedGate(UmbfyLicenseInfo license) => _license = license;

        public Task<UmbfyLicenseInfo> EvaluateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_license);
    }
}
