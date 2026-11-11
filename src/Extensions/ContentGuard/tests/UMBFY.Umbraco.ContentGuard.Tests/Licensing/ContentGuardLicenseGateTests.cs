using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.Shared.Licensing;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Licensing;

public sealed class ContentGuardLicenseGateTests
{
    [Fact]
    public async Task Standalone_Without_Hub_LicenseContext_Is_Free_Not_Usable()
    {
        ServiceCollection services = new();
        services.AddSingleton<IContentGuardLicenseGate, ContentGuardLicenseGate>();
        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);

        // Boot-time DI validation must still succeed without IUmbfyLicenseContext.
        IContentGuardLicenseGate gate = provider.GetRequiredService<IContentGuardLicenseGate>();
        UmbfyLicenseInfo info = await gate.EvaluateAsync();

        // This used to assert IsUsable == true, which meant uninstalling the Hub
        // package granted every paid capability. Standalone is Free, not licensed.
        Assert.False(info.IsUsable);
        Assert.Equal(UmbfyLicenseState.Unavailable, info.State);
        Assert.Equal(ContentGuardConstants.PackageId, info.PackageId);
        Assert.Equal("Standalone", info.PlanName);
        Assert.Equal(ContentGuardEntitlementPolicy.EditionFree, info.Edition);
    }

    [Fact]
    public async Task Hub_LicenseContext_Is_Preferred_When_Registered()
    {
        ServiceCollection services = new();
        services.AddSingleton<IUmbfyLicenseContext>(_ => new StubLicenseContext(
            UmbfyLicenseInfo.Unlicensed(ContentGuardConstants.PackageId, "hub-says-no")));
        services.AddSingleton<IContentGuardLicenseGate, ContentGuardLicenseGate>();
        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);

        UmbfyLicenseInfo info = await provider.GetRequiredService<IContentGuardLicenseGate>().EvaluateAsync();

        Assert.False(info.IsUsable);
        Assert.Equal(UmbfyLicenseState.Unlicensed, info.State);
        Assert.Equal("hub-says-no", info.Reason);
    }

    private sealed class StubLicenseContext(UmbfyLicenseInfo info) : IUmbfyLicenseContext
    {
        public Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult(info);
    }
}
