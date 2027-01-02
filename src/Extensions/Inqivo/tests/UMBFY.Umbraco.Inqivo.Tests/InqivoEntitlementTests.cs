using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
using UMBFY.Umbraco.Inqivo.Licensing;
using UMBFY.Umbraco.Shared.Licensing;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class InqivoEntitlementTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly string[] ProKeys = InqivoFeatures.All.Where(feature => !feature.Core).Select(feature => feature.Key).ToArray();

    [Theory]
    [InlineData(null, "localhost", true, true)]
    [InlineData(null, "local-site.test", true, true)]
    [InlineData(null, "localhost", false, false)]
    [InlineData(null, null, true, false)]
    [InlineData("https://example.com", "localhost", true, false)]
    [InlineData("https://example.com", null, true, false)]
    [InlineData("http://127.0.0.1:5000/", null, false, true)]
    [InlineData("https://demo.local", "demo.local", false, true)]
    [InlineData("https://demo.local", "example.com", true, false)]
    [InlineData("http://[::1]:5000/", null, false, true)]
    [InlineData("http://localhost.evil.example", "localhost", true, false)]
    [InlineData("bad-url", "localhost", true, false)]
    [InlineData("http://person@localhost", "localhost", true, false)]
    public void DevelopmentHostRequiresTrustedHostContext(string? configured, string? request, bool isDevelopment, bool expected) =>
        Assert.Equal(expected, InqivoEntitlements.IsDevelopment(configured, request, isDevelopment));

    [Fact]
    public void DevelopmentGrantsEveryKnownFeatureEvenWithAnExpiredLicence()
    {
        var snapshot = InqivoEntitlementSnapshot.Resolve(true, Licence(UmbfyLicenseState.Expired, Now.AddDays(-1)), Now);
        Assert.All(InqivoFeatures.All, feature => Assert.True(snapshot.Allows(feature.Key)));
        Assert.False(snapshot.Allows("inqivo.nonexistent"));
    }

    [Fact]
    public void FreeWorksWithoutHubAndExplicitCapabilitiesAreRequiredForPro()
    {
        AssertFree(InqivoEntitlementSnapshot.Resolve(false, null, Now));
        AssertFree(InqivoEntitlementSnapshot.Resolve(false, Licence(UmbfyLicenseState.Active, null, []), Now));
        AssertFree(InqivoEntitlementSnapshot.Resolve(false, new UmbfyLicenseInfo
        {
            PackageId = InqivoConstants.PackageId, State = UmbfyLicenseState.Active, IsUsable = true,
            PlanName = "Inqivo Pro", Capabilities = null,
        }, Now));
        AssertFree(InqivoEntitlementSnapshot.Resolve(false, Licence(UmbfyLicenseState.Active, null, ["*", "foreign.feature"]), Now));
        var partial = InqivoEntitlementSnapshot.Resolve(false, Licence(UmbfyLicenseState.Active, null, [InqivoFeatures.Webhooks]), Now);
        Assert.True(partial.Allows(InqivoFeatures.Webhooks));
        Assert.False(partial.Allows(InqivoFeatures.Crm));
        Assert.True(partial.Allows(InqivoFeatures.Email));
        Assert.True(partial.Allows(InqivoFeatures.Privacy));
    }

    [Theory]
    [InlineData(UmbfyLicenseState.Unlicensed)]
    [InlineData(UmbfyLicenseState.Expired)]
    [InlineData(UmbfyLicenseState.Revoked)]
    [InlineData(UmbfyLicenseState.Suspended)]
    [InlineData(UmbfyLicenseState.Unavailable)]
    [InlineData(UmbfyLicenseState.Unknown)]
    public void UnusableStatesNeverGrantProEvenWithExplicitKeys(UmbfyLicenseState state) =>
        AssertFree(InqivoEntitlementSnapshot.Resolve(false, Licence(state, null), Now));

    [Fact]
    public void SubscriptionExpiresAtTheBoundaryAndPerpetualDoesNotRequireAnEndDate()
    {
        UmbfyLicenseInfo subscription = Licence(UmbfyLicenseState.Active, Now.AddDays(1));
        Assert.All(ProKeys, key => Assert.True(InqivoEntitlementSnapshot.Resolve(false, subscription, Now).Allows(key)));
        // Hub may still have a previously usable cached result: expiry is independently checked.
        AssertFree(InqivoEntitlementSnapshot.Resolve(false, subscription, Now.AddDays(1)));
        UmbfyLicenseInfo perpetual = Licence(UmbfyLicenseState.Active, null);
        Assert.All(ProKeys, key => Assert.True(InqivoEntitlementSnapshot.Resolve(false, perpetual, Now.AddYears(10)).Allows(key)));
        AssertFree(InqivoEntitlementSnapshot.Resolve(false, Licence(UmbfyLicenseState.Grace, Now.AddDays(-1)), Now));
        AssertFree(InqivoEntitlementSnapshot.Resolve(false, new UmbfyLicenseInfo
        {
            PackageId = "Other.Package", State = UmbfyLicenseState.Active, IsUsable = true, Capabilities = ProKeys,
        }, Now));
        AssertFree(InqivoEntitlementSnapshot.Resolve(false, new UmbfyLicenseInfo
        {
            PackageId = InqivoConstants.PackageId, State = UmbfyLicenseState.Active, IsUsable = false, Capabilities = ProKeys,
        }, Now));
    }

    [Fact]
    public async Task DevelopmentSkipsHubAndHubFailureFallsBackToFree()
    {
        var context = new FailingContext();
        using ServiceProvider services = new ServiceCollection().AddSingleton<IUmbfyLicenseContext>(context).BuildServiceProvider();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { [InqivoEntitlements.ApplicationUrl] = "https://localhost" }).Build();
        var http = new HttpContextAccessor();
        var environment = new TestEnvironment();
        var entitlements = new InqivoEntitlements(services, configuration, http, environment);
        Assert.True((await entitlements.GetAsync(default)).Allows(InqivoFeatures.Analytics));
        Assert.Equal(0, context.Calls);
        configuration[InqivoEntitlements.ApplicationUrl] = "https://www.example.com";
        AssertFree(await entitlements.GetAsync(default));
        Assert.Equal(1, context.Calls);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => entitlements.GetAsync(new CancellationToken(true)));
        Assert.Equal(1, context.Calls);
    }

    [Fact]
    public void PortalCapabilityCatalog_MatchesThePackage()
    {
        string expected = JsonSerializer.Serialize(InqivoFeatures.All.Select(feature =>
            new { key = feature.Key, name = feature.Name, group = feature.Group, core = feature.Core }),
            new JsonSerializerOptions { WriteIndented = true }) + "\n";
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "LICENSE-COMMERCIAL.txt")))
            root = root.Parent;
        Assert.NotNull(root);
        string fileName = InqivoConstants.PackageId + ".capabilities.json";
        string[] paths =
        [
            Path.Combine(root!.FullName, "src", "Extensions", "Inqivo", "docs", fileName),
            Path.Combine(root.FullName, "src", "Ecosystem", "UMBFY.Ecosystem.Application", "Catalog", fileName),
        ];
        foreach (string path in paths)
        {
            if (Environment.GetEnvironmentVariable("UMBFY_UPDATE_GENERATED") == "1")
                File.WriteAllText(path, expected);
            Assert.Equal(expected.Replace("\r\n", "\n"), File.ReadAllText(path).Replace("\r\n", "\n"));
        }
        Assert.Equal(InqivoFeatures.All.Count, InqivoFeatures.All.Select(feature => feature.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    private static UmbfyLicenseInfo Licence(UmbfyLicenseState state, DateTimeOffset? validUntil, string[]? capabilities = null) => new()
    {
        PackageId = InqivoConstants.PackageId, State = state, IsUsable = true,
        ValidUntil = validUntil, Capabilities = capabilities ?? ProKeys,
    };

    private static void AssertFree(InqivoEntitlementSnapshot snapshot) =>
        Assert.All(InqivoFeatures.All, feature => Assert.Equal(feature.Core, snapshot.Allows(feature.Key)));

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "Inqivo.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class FailingContext : IUmbfyLicenseContext
    {
        public int Calls { get; private set; }

        public Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default)
        {
            Calls++;
            throw new InvalidOperationException("Synthetic Hub outage.");
        }
    }
}
