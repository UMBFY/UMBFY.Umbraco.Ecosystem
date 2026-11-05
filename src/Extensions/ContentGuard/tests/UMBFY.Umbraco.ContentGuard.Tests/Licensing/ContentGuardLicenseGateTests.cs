using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.Shared.Licensing;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Licensing;

public sealed class ContentGuardLicenseGateTests
{
    [Fact]
    public async Task Standalone_Without_Hub_LicenseContext_Is_Usable()
    {
        ServiceCollection services = new();
        services.AddSingleton<IContentGuardLicenseGate, ContentGuardLicenseGate>();
        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);

        // Boot-time DI validation must succeed without IUmbfyLicenseContext registered.
        IContentGuardLicenseGate gate = provider.GetRequiredService<IContentGuardLicenseGate>();
        UmbfyLicenseInfo info = await gate.EvaluateAsync();

        Assert.True(info.IsUsable);
        Assert.Equal(UmbfyLicenseState.Active, info.State);
        Assert.Equal(ContentGuardConstants.PackageId, info.PackageId);
        Assert.Equal("Standalone", info.PlanName);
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
