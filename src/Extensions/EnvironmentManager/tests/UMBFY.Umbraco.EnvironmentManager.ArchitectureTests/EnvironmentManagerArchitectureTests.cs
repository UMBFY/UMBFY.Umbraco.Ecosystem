using NetArchTest.Rules;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.ArchitectureTests;

public sealed class EnvironmentManagerArchitectureTests
{
    [Fact]
    public void Domain_MustNotDependOnHttpApiOrFrontend()
    {
        TestResult result = Types.InAssembly(typeof(ManagedEnvironment).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Contracts")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "Microsoft.AspNetCore.Mvc",
                "Umbraco.Cms.Api.Management",
                "UMBFY.Umbraco.Web",
                "UMBFY.Umbraco.Core")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Package_MustNotDependOnEcosystemWebOrCore()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Domain_MustNotDependOnConcreteDatabase()
    {
        TestResult result = Types.InAssembly(typeof(ManagedEnvironment).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Contracts")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Safety")
            .ShouldNot()
            .HaveDependencyOnAny("NPoco", "Umbraco.Cms.Infrastructure.Persistence", "Umbraco.Cms.Infrastructure.Scoping")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Persistence_MustNotDependOnManagementApiControllers()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Persistence")
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.EnvironmentManager.Api", "Microsoft.AspNetCore.Mvc")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    private static string Format(TestResult result)
    {
        if (result.FailingTypeNames is null || result.FailingTypeNames.Count == 0)
        {
            return "Architecture rule failed.";
        }

        return "Architecture rule failed: " + string.Join(", ", result.FailingTypeNames);
    }
}
