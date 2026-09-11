using System.Reflection;
using UMBFY.Umbraco.Hub.Diagnostics;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class UmbfyHubDiagnosticsProviderDiTests
{
    [Fact]
    public void Has_Single_Public_Constructor_To_Avoid_Di_Ambiguity()
    {
        ConstructorInfo[] ctors = typeof(UmbfyHubDiagnosticsProvider).GetConstructors();
        Assert.Single(ctors);
        ParameterInfo[] parameters = ctors[0].GetParameters();
        Assert.Equal(2, parameters.Length);
        Assert.Equal(typeof(IUmbfyPackageRegistry), parameters[0].ParameterType);
        Assert.DoesNotContain(parameters, p => p.ParameterType == typeof(IServiceProvider));
    }

    [Fact]
    public void Manual_Construction_Works_Without_UmbracoVersion()
    {
        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry([new HubUmbfyPackage()]);
        var provider = new UmbfyHubDiagnosticsProvider(registry, umbracoVersion: null);
        Assert.Equal(HubConstants.PackageId, provider.PackageId);
        Assert.True(provider.HasDiagnostics);
    }
}
