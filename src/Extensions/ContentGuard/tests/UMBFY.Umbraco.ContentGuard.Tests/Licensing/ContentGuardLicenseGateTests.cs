using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentGuard.Licensing;
using UMBFY.Umbraco.Shared.Licensing;
using Xunit;
using IHostingEnvironment = Umbraco.Cms.Core.Hosting.IHostingEnvironment;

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

    [Theory]
    // In a request the address in the browser decides.
    [InlineData("localhost:44321", null, true)]
    [InlineData("127.0.0.1", null, true)]
    [InlineData("shop.localhost", null, true)]
    [InlineData("shop.test", null, true)]
    [InlineData("shop.example", null, false)]
    [InlineData("localhost.example", null, false)]
    [InlineData("staging.shop.example", null, false)]
    [InlineData("shop.example", "https://localhost/", false)]
    // Without a request the address of the website does; no known address is never "development".
    [InlineData(null, "https://localhost:44321/", true)]
    [InlineData(null, "https://shop.example/", false)]
    [InlineData(null, null, false)]
    public async Task DevelopmentHosts_HaveEveryFeature_OtherHostsNeedALicence(string? browser, string? site, bool free)
    {
        foreach (bool hub in new[] { true, false })
        {
            ServiceCollection services = new();
            var hosting = DispatchProxy.Create<IHostingEnvironment, HostingProxy>();
            ((HostingProxy)(object)hosting).MainUrl = site is null ? null : new Uri(site);
            services.AddSingleton(hosting);
            HttpContextAccessor http = new();
            if (browser is not null)
            {
                http.HttpContext = new DefaultHttpContext { Request = { Host = new HostString(browser) } };
            }

            services.AddSingleton<IHttpContextAccessor>(http);
            if (hub)
            {
                services.AddSingleton<IUmbfyLicenseContext>(_ => new StubLicenseContext(
                    UmbfyLicenseInfo.Unlicensed(ContentGuardConstants.PackageId, "hub-says-no")));
            }

            services.AddSingleton<IContentGuardLicenseGate, ContentGuardLicenseGate>();
            await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
            var gate = provider.GetRequiredService<IContentGuardLicenseGate>();
            var entitlements = new ContentGuardEntitlements(gate, NullLogger<ContentGuardEntitlements>.Instance);

            Assert.Equal(free, (await gate.EvaluateAsync()).IsUsable);
            foreach (string capability in ContentGuardCapabilities.All)
            {
                Assert.Equal(
                    free || ContentGuardEntitlementPolicy.IsFreeCapability(capability),
                    await entitlements.IsGrantedAsync(capability));
            }
        }
    }

    public class HostingProxy : DispatchProxy
    {
        public Uri? MainUrl { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == "get_ApplicationMainUrl" ? MainUrl : throw new NotSupportedException(targetMethod?.Name);
    }

    private sealed class StubLicenseContext(UmbfyLicenseInfo info) : IUmbfyLicenseContext
    {
        public Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult(info);
    }
}
