using NetArchTest.Rules;
using UMBFY.Umbraco.Collaboration.Resources;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.ArchitectureTests;

public sealed class CollaborationArchitectureTests
{
    [Fact]
    public void DomainModels_MustNotDependOnUmbracoOrWeb()
    {
        TestResult result = Types.InAssembly(typeof(CollaborationResource).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Resources")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Domain")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Presence")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Sessions")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Contracts")
            .ShouldNot()
            .HaveDependencyOnAny("Umbraco.Cms", "UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Package_MustNotDependOnEcosystemWeb()
    {
        TestResult result = Types.InAssembly(typeof(CollaborationConstants).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void DomainAndContracts_MustNotDependOnSignalR()
    {
        TestResult result = Types.InAssembly(typeof(CollaborationResource).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Resources")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Domain")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Presence")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Sessions")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Contracts")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Changes")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Conflicts")
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.AspNetCore.SignalR", "Microsoft.AspNetCore.Http.Connections")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Conflicts_MustNotDependOnUmbraco()
    {
        TestResult result = Types.InAssembly(typeof(CollaborationResource).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Conflicts")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Domain")
            .ShouldNot()
            .HaveDependencyOnAny("Umbraco.Cms", "UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Presence_MustNotDependOnRedis()
    {
        TestResult result = Types.InAssembly(typeof(CollaborationResource).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Presence")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Contracts")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Conflicts")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Changes")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.Collaboration.Domain")
            .ShouldNot()
            .HaveDependencyOnAny("StackExchange.Redis", "Microsoft.Extensions.Caching.StackExchangeRedis")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Infrastructure_MayHostRedis_ButNotLeakIntoPresenceNamespace()
    {
        TestResult redisTypesOnlyInInfrastructure = Types.InAssembly(typeof(CollaborationConstants).Assembly)
            .That()
            .HaveDependencyOn("StackExchange.Redis")
            .Should()
            .ResideInNamespaceStartingWith("UMBFY.Umbraco.Collaboration.Infrastructure")
            .Or()
            .ResideInNamespaceStartingWith("UMBFY.Umbraco.Collaboration.Composers")
            .GetResult();

        Assert.True(redisTypesOnlyInInfrastructure.IsSuccessful, Format(redisTypesOnlyInInfrastructure));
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
