using UMBFY.Umbraco.Shared.Packages;
using Xunit;

namespace UMBFY.Umbraco.Architecture.Tests;

public sealed class PackageRegistryFoundationTests
{
    [Fact]
    public void Shared_Exposes_Package_Registry_Contracts()
    {
        Assert.True(typeof(IUmbfyPackage).IsInterface);
        Assert.True(typeof(IUmbfyPackageRegistry).IsInterface);
        Assert.True(typeof(UmbfyPackageRegistry).IsSealed);
        Assert.Contains(typeof(UmbfyPackageCapabilities), Enum.GetValues<UmbfyPackageCapabilities>());
    }

    [Fact]
    public void Shared_Capability_Provider_Contracts_Exist_For_Later_Phases()
    {
        Assert.True(typeof(UMBFY.Umbraco.Shared.Configuration.IUmbfyPackageConfigurationProvider).IsInterface);
        Assert.True(typeof(UMBFY.Umbraco.Shared.Health.IUmbfyPackageHealthProvider).IsInterface);
        Assert.True(typeof(UMBFY.Umbraco.Shared.Support.IUmbfyPackageSupportProvider).IsInterface);
    }
}
