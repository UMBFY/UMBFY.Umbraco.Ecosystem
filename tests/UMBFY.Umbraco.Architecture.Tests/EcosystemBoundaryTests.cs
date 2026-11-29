using NetArchTest.Rules;
using UMBFY.Ecosystem.Api.Auth;
using UMBFY.Ecosystem.Domain.Entities;
using Xunit;

namespace UMBFY.Umbraco.Architecture.Tests;

public sealed class EcosystemBoundaryTests
{
    [Fact]
    public void Ecosystem_Domain_Has_No_EF_Dependency()
    {
        string[] referenced = typeof(Organization).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .ToArray();

        Assert.DoesNotContain(referenced, name => name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        Assert.DoesNotContain("UMBFY.Umbraco.Hub", referenced);
        Assert.DoesNotContain("Umbraco.Cms.Core", referenced);
    }

    [Fact]
    public void Ecosystem_Api_Does_Not_Reference_Umbraco_Extension_Packages()
    {
        string[] referenced = typeof(InstallationAuthDefaults).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .ToArray();

        Assert.DoesNotContain("UMBFY.Umbraco.Hub", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.MediaOrder", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Collaboration", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.ContentGuard", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Web", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Core", referenced);
        Assert.Contains("UMBFY.Ecosystem.Infrastructure", referenced);
        Assert.Contains("UMBFY.Ecosystem.Application", referenced);
    }

    [Fact]
    public void Ecosystem_Ui_Is_Presentation_Only()
    {
        string[] referenced = typeof(UMBFY.Ecosystem.Ui.UiFormat).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .ToArray();

        Assert.DoesNotContain(referenced, name => name.StartsWith("UMBFY.", StringComparison.Ordinal));
        Assert.DoesNotContain(referenced, name => name.StartsWith("Umbraco.", StringComparison.Ordinal));
        Assert.DoesNotContain(referenced, name => name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Ecosystem_Domain_Types_Live_In_Domain_Assembly()
    {
        TestResult result = Types.InAssembly(typeof(Organization).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore")
            .GetResult();

        Assert.True(result.IsSuccessful, result.FailingTypeNames is { Count: > 0 }
            ? string.Join(", ", result.FailingTypeNames)
            : "rule failed");
    }
}
