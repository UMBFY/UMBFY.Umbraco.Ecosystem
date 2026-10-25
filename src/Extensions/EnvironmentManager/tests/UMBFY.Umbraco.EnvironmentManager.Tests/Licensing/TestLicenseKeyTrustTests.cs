using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Licensing;

public sealed class TestLicenseKeyTrustTests
{
    [Theory]
    [InlineData("Development", false, true)]
    [InlineData("Development", true, true)]
    [InlineData("Staging", false, false)]
    [InlineData("Staging", true, true)]
    [InlineData("Production", false, false)]
    [InlineData("Production", true, false)]
    public void TestKey_IsNeverTrustedInProduction(string environmentName, bool optIn, bool expected) =>
        Assert.Equal(expected, EnvironmentManagerTrustedKeys.ShouldTrustTestKey(new Env(environmentName), optIn));

    [Fact]
    public void Load_WithoutTheTestKey_TrustsNothing() =>
        Assert.Empty(EnvironmentManagerTrustedKeys.Load(includeTestKey: false));

    [Fact]
    public void Load_WithTheTestKey_TrustsIt() =>
        Assert.Contains(EnvironmentManagerTrustedKeys.Load(includeTestKey: true), k => k.KeyId == EnvironmentManagerTrustedKeys.TestKeyId);

    private sealed class Env(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
