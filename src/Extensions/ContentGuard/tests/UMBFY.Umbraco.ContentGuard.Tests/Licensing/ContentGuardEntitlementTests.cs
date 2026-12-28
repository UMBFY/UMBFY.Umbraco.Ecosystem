using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using UMBFY.Umbraco.Shared.Licensing;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Licensing;

public sealed class ContentGuardEntitlementTests
{
    private static ContentGuardEntitlements For(UmbfyLicenseInfo license) =>
        new(new StubGate(license), NullLogger<ContentGuardEntitlements>.Instance);

    private static UmbfyLicenseInfo Licence(string edition, bool usable = true) =>
        new()
        {
            PackageId = ContentGuardConstants.PackageId,
            State = usable ? UmbfyLicenseState.Active : UmbfyLicenseState.Unavailable,
            IsUsable = usable,
            Edition = edition,
            PlanName = edition,
        };

    // ---- the matrix ----

    [Theory]
    [InlineData(ContentGuardCapabilities.WhereUsed)]
    [InlineData(ContentGuardCapabilities.SafeDeleteWarn)]
    public async Task FreeCapabilities_AreGrantedWithNoUsableLicence(string capability)
    {
        var entitlements = For(UmbfyLicenseInfo.Unavailable(ContentGuardConstants.PackageId, reason: "no licence"));

        Assert.True(await entitlements.IsGrantedAsync(capability));
    }

    [Theory]
    [InlineData(ContentGuardCapabilities.SafeDeleteEnforce)]
    [InlineData(ContentGuardCapabilities.PublishGuard)]
    [InlineData(ContentGuardCapabilities.ContentHealth)]
    [InlineData(ContentGuardCapabilities.Impact)]
    [InlineData(ContentGuardCapabilities.MultilingualValidation)]
    [InlineData(ContentGuardCapabilities.CustomReferenceProviders)]
    [InlineData(ContentGuardCapabilities.Reporting)]
    public async Task PaidCapabilities_AreRefusedWithNoUsableLicence(string capability)
    {
        var entitlements = For(UmbfyLicenseInfo.Unavailable(ContentGuardConstants.PackageId, reason: "no licence"));

        var decision = await entitlements.EvaluateAsync(capability);

        Assert.False(decision.Granted);
        Assert.Equal(ContentGuardEntitlementPolicy.EditionFree, decision.Edition);
        Assert.False(string.IsNullOrWhiteSpace(decision.Reason));
    }

    [Fact]
    public async Task UsableFreeLicence_DoesNotReachProfessionalFeatures()
    {
        var entitlements = For(Licence(ContentGuardEntitlementPolicy.EditionFree));

        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.WhereUsed));
        Assert.False(await entitlements.IsGrantedAsync(ContentGuardCapabilities.ContentHealth));
    }

    [Fact]
    public async Task Professional_GetsEnforcementAndTheSiteWideViews()
    {
        var entitlements = For(Licence(ContentGuardEntitlementPolicy.EditionProfessional));

        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.SafeDeleteEnforce));
        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.PublishGuard));
        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.ContentHealth));
        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.Impact));

        // Agency-only.
        Assert.False(await entitlements.IsGrantedAsync(ContentGuardCapabilities.MultilingualValidation));
        Assert.False(await entitlements.IsGrantedAsync(ContentGuardCapabilities.Reporting));
    }

    [Theory]
    [InlineData(ContentGuardEntitlementPolicy.EditionAgency)]
    [InlineData(ContentGuardEntitlementPolicy.EditionEnterprise)]
    public async Task AgencyAndEnterprise_GetEverything(string edition)
    {
        var entitlements = For(Licence(edition));

        foreach (var capability in ContentGuardCapabilities.All)
        {
            Assert.True(await entitlements.IsGrantedAsync(capability), capability);
        }
    }

    [Theory]
    [InlineData("Ultimate")]
    [InlineData("professional-trial")]
    [InlineData("")]
    [InlineData(null)]
    public async Task UnknownEdition_NeverInventsPaidAccess(string? edition)
    {
        var entitlements = For(Licence(edition!));

        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.WhereUsed));
        Assert.False(await entitlements.IsGrantedAsync(ContentGuardCapabilities.PublishGuard));
    }

    [Fact]
    public async Task EditionMatching_IsCaseInsensitive()
    {
        var entitlements = For(Licence("PROFESSIONAL"));

        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.PublishGuard));
    }

    // ---- the hole this change closed ----

    [Fact]
    public async Task WithoutHub_TheInstallationIsFree_NotFullyLicensed()
    {
        // A real gate with no IUmbfyLicenseContext registered: exactly a Content
        // Guard install without the Hub package.
        var gate = new ContentGuardLicenseGate(new EmptyServiceProvider());

        UmbfyLicenseInfo standalone = await gate.EvaluateAsync();

        // Previously reported Active/usable, which granted every paid capability
        // to anyone who removed the Hub package.
        Assert.False(standalone.IsUsable);
        Assert.Equal(UmbfyLicenseState.Unavailable, standalone.State);
        Assert.Equal(ContentGuardEntitlementPolicy.EditionFree, standalone.Edition);
    }

    [Fact]
    public async Task WithoutHub_FreeFeaturesStillWork_PaidDoNot()
    {
        var entitlements = new ContentGuardEntitlements(
            new ContentGuardLicenseGate(new EmptyServiceProvider()),
            NullLogger<ContentGuardEntitlements>.Instance);

        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.WhereUsed));
        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.SafeDeleteWarn));
        Assert.False(await entitlements.IsGrantedAsync(ContentGuardCapabilities.PublishGuard));
        Assert.False(await entitlements.IsGrantedAsync(ContentGuardCapabilities.ContentHealth));
    }

    // ---- never break the site to enforce a licence ----

    [Fact]
    public async Task AThrowingLicenceContext_DegradesToFree_AndDoesNotThrow()
    {
        var entitlements = new ContentGuardEntitlements(
            new ThrowingGate(),
            NullLogger<ContentGuardEntitlements>.Instance);

        Assert.True(await entitlements.IsGrantedAsync(ContentGuardCapabilities.WhereUsed));
        Assert.False(await entitlements.IsGrantedAsync(ContentGuardCapabilities.ContentHealth));
    }

    [Fact]
    public async Task Unlicensed_SafeDeleteBlock_DegradesToWarn_NeverRefuses()
    {
        var policy = new ContentGuardEffectivePolicy(Standalone());

        Assert.Equal(
            SafeDeletePolicyMode.Warn,
            await policy.GetSafeDeleteModeAsync(SafeDeletePolicyMode.Block));
        Assert.Equal(
            SafeDeletePolicyMode.Warn,
            await policy.GetSafeDeleteModeAsync(SafeDeletePolicyMode.RequireConfirmation));
    }

    [Fact]
    public async Task Licensed_SafeDeleteKeepsTheConfiguredMode()
    {
        var policy = new ContentGuardEffectivePolicy(
            For(Licence(ContentGuardEntitlementPolicy.EditionProfessional)));

        Assert.Equal(
            SafeDeletePolicyMode.Block,
            await policy.GetSafeDeleteModeAsync(SafeDeletePolicyMode.Block));
    }

    [Fact]
    public async Task Unlicensed_PublishGuardStandsDown_SoPublishingIsNotRefused()
    {
        var policy = new ContentGuardEffectivePolicy(Standalone());

        Assert.False(await policy.IsPublishGuardEnabledAsync(configured: true));
    }

    [Fact]
    public async Task ConfiguredOff_StaysOff_EvenWhenLicensed()
    {
        var policy = new ContentGuardEffectivePolicy(
            For(Licence(ContentGuardEntitlementPolicy.EditionEnterprise)));

        Assert.False(await policy.IsPublishGuardEnabledAsync(configured: false));
        Assert.False(await policy.IsMultilingualValidationEnabledAsync(configured: false));
    }

    [Fact]
    public async Task EveryCapabilityIsCoveredByTheMatrix()
    {
        var entitlements = For(Licence(ContentGuardEntitlementPolicy.EditionAgency));

        foreach (var capability in ContentGuardCapabilities.All)
        {
            var decision = await entitlements.EvaluateAsync(capability);
            Assert.Equal(capability, decision.Capability);
        }
    }

    private static ContentGuardEntitlements Standalone() =>
        new(new ContentGuardLicenseGate(new EmptyServiceProvider()),
            NullLogger<ContentGuardEntitlements>.Instance);

    /// <summary>A container with nothing registered — Content Guard without the Hub.</summary>
    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    private sealed class StubGate : IContentGuardLicenseGate
    {
        private readonly UmbfyLicenseInfo _license;

        public StubGate(UmbfyLicenseInfo license) => _license = license;

        public Task<UmbfyLicenseInfo> EvaluateAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_license);
    }

    private sealed class ThrowingGate : IContentGuardLicenseGate
    {
        public Task<UmbfyLicenseInfo> EvaluateAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("portal unreachable");
    }
}
