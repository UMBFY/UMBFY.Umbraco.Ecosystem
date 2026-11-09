using NetArchTest.Rules;
using UMBFY.Umbraco.StarterKit.Composers;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.ArchitectureTests;

public sealed class StarterKitArchitectureTests
{
    [Fact]
    public void Package_MustNotDependOnEcosystemWebOrCore()
    {
        TestResult result = Types.InAssembly(typeof(StarterKitConstants).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core", "UMBFY.Ecosystem")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Package_MayReferenceShared_Only()
    {
        string[] referenced = typeof(StarterKitConstants).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .Where(name => name.StartsWith("UMBFY.Umbraco.", StringComparison.Ordinal)
                           && name != "UMBFY.Umbraco.StarterKit")
            .ToArray();

        Assert.All(referenced, name => Assert.Equal("UMBFY.Umbraco.Shared", name));
        Assert.DoesNotContain("UMBFY.Umbraco.Hub", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Web", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Core", referenced);
    }

    [Fact]
    public void DesignSystem_MustNotDependOnUmbracoWebCommon()
    {
        TestResult result = Types.InAssembly(typeof(DesignTokens).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.StarterKit.DesignSystem")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Web.Common",
                "Umbraco.Cms.Infrastructure",
                "UMBFY.Umbraco.Web")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ThemeEngineContracts_MustNotDependOnUmbracoWeb()
    {
        TestResult result = Types.InAssembly(typeof(IThemeRegistry).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.StarterKit.ThemeEngine")
            .ShouldNot()
            .HaveDependencyOnAny("Umbraco.Cms.Web.Common", "UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ModuleRegistration_ExposesComposerAndModule()
    {
        Assert.NotNull(typeof(StarterKitModule));
        Assert.NotNull(typeof(StarterKitComposer));
        Assert.Contains(typeof(IComposer), typeof(StarterKitComposer).GetInterfaces());
    }

    [Fact]
    public void Components_MustNotDependOnEcosystemWeb()
    {
        TestResult result = Types.InAssembly(typeof(StarterKitConstants).Assembly)
            .That()
            .ResideInNamespaceStartingWith("UMBFY.Umbraco.StarterKit.Components")
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core", "UMBFY.Ecosystem")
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
