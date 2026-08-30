using NetArchTest.Rules;
using UMBFY.Umbraco.Collaboration;
using UMBFY.Umbraco.Core;
using UMBFY.Umbraco.MediaOrder;
using UMBFY.Umbraco.Shared;
using Xunit;

namespace UMBFY.Umbraco.Architecture.Tests;

public sealed class DependencyBoundaryTests
{
    [Fact]
    public void Extensions_MustNotDependOnWebOrCore()
    {
        TestResult mediaOrder = Types.InAssembly(typeof(MediaOrderConstants).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        TestResult collaboration = Types.InAssembly(typeof(CollaborationConstants).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        Assert.True(mediaOrder.IsSuccessful, Format(mediaOrder));
        Assert.True(collaboration.IsSuccessful, Format(collaboration));
    }

    [Fact]
    public void Shared_MustNotDependOnWebCoreOrExtensions()
    {
        TestResult result = Types.InAssembly(typeof(Ensure).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.Web",
                "UMBFY.Umbraco.Core",
                "UMBFY.Umbraco.MediaOrder")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Core_MustNotDependOnWebOrExtensions()
    {
        TestResult result = Types.InAssembly(typeof(EcosystemDescriptor).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.MediaOrder")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void Core_MayDependOnShared()
    {
        Assert.NotNull(typeof(EcosystemDescriptor).Assembly.GetReferencedAssemblies()
            .SingleOrDefault(name => name.Name == "UMBFY.Umbraco.Shared"));
    }

    [Fact]
    public void Web_ReferencesCoreSharedAndExtensions()
    {
        string[] referenced = typeof(Program).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name)
            .Where(name => name is not null)
            .Select(name => name!)
            .ToArray();

        Assert.Contains("UMBFY.Umbraco.Core", referenced);
        Assert.Contains("UMBFY.Umbraco.Shared", referenced);
        Assert.Contains("UMBFY.Umbraco.MediaOrder", referenced);
        Assert.Contains("UMBFY.Umbraco.Collaboration", referenced);
    }

    [Fact]
    public void MediaOrder_DoesNotReferenceOtherExtensionAssemblies()
    {
        string[] referenced = typeof(MediaOrderConstants).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .Where(name => name.StartsWith("UMBFY.Umbraco.", StringComparison.Ordinal)
                           && name != "UMBFY.Umbraco.MediaOrder")
            .ToArray();

        Assert.DoesNotContain(referenced, name => name != "UMBFY.Umbraco.Shared");
    }

    [Fact]
    public void Collaboration_DoesNotReferenceOtherExtensionAssemblies()
    {
        string[] referenced = typeof(CollaborationConstants).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .Where(name => name.StartsWith("UMBFY.Umbraco.", StringComparison.Ordinal)
                           && name != "UMBFY.Umbraco.Collaboration")
            .ToArray();

        Assert.Empty(referenced);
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
