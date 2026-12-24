using NetArchTest.Rules;
using UMBFY.Umbraco.Collaboration;
using UMBFY.Umbraco.ContentGuard;
using UMBFY.Umbraco.ContentStudio;
using UMBFY.Umbraco.Core;
using UMBFY.Umbraco.EnvironmentManager;
using UMBFY.Umbraco.Hub;
using UMBFY.Umbraco.MediaOrder;
using UMBFY.Umbraco.PropertyRules;
using UMBFY.Umbraco.Shared;
using UMBFY.Umbraco.StarterKit;
using UMBFY.Umbraco.Web;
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

        TestResult contentGuard = Types.InAssembly(typeof(ContentGuardConstants).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        TestResult environmentManager = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        TestResult hub = Types.InAssembly(typeof(HubConstants).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        TestResult starterKit = Types.InAssembly(typeof(StarterKitConstants).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        TestResult contentStudio = Types.InAssembly(typeof(ContentStudioConstants).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("UMBFY.Umbraco.Web", "UMBFY.Umbraco.Core")
            .GetResult();

        Assert.True(mediaOrder.IsSuccessful, Format(mediaOrder));
        Assert.True(collaboration.IsSuccessful, Format(collaboration));
        Assert.True(contentGuard.IsSuccessful, Format(contentGuard));
        Assert.True(environmentManager.IsSuccessful, Format(environmentManager));
        Assert.True(hub.IsSuccessful, Format(hub));
        Assert.True(starterKit.IsSuccessful, Format(starterKit));
        Assert.True(contentStudio.IsSuccessful, Format(contentStudio));
    }

    [Fact]
    public void Shared_MustNotDependOnWebCoreOrExtensions()
    {
        TestResult result = Types.InAssembly(typeof(Ensure).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.Web",
                "UMBFY.Umbraco.Core",
                "UMBFY.Umbraco.MediaOrder",
                "UMBFY.Umbraco.Collaboration",
                "UMBFY.Umbraco.ContentGuard",
                "UMBFY.Umbraco.EnvironmentManager",
                "UMBFY.Umbraco.Hub",
                "UMBFY.Umbraco.StarterKit",
                "UMBFY.Umbraco.ContentStudio")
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
        string[] referenced = typeof(ValidationHostMarker).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name)
            .Where(name => name is not null)
            .Select(name => name!)
            .ToArray();

        Assert.Contains("UMBFY.Umbraco.Core", referenced);
        Assert.Contains("UMBFY.Umbraco.Shared", referenced);
        Assert.Contains("UMBFY.Umbraco.Hub", referenced);
        Assert.Contains("UMBFY.Umbraco.MediaOrder", referenced);
        Assert.Contains("UMBFY.Umbraco.Collaboration", referenced);
        Assert.Contains("UMBFY.Umbraco.ContentGuard", referenced);
        Assert.Contains("UMBFY.Umbraco.EnvironmentManager", referenced);
        Assert.Contains("UMBFY.Umbraco.StarterKit", referenced);
        Assert.Contains("UMBFY.Umbraco.ContentStudio", referenced);
    }

    [Fact]
    public void StarterKit_MayReferenceShared_Only()
    {
        AssertAllowedPackageReferences(
            typeof(StarterKitConstants).Assembly,
            selfName: "UMBFY.Umbraco.StarterKit");
    }

    [Fact]
    public void MediaOrder_MayReferenceShared_Only()
    {
        AssertAllowedPackageReferences(
            typeof(MediaOrderConstants).Assembly,
            selfName: "UMBFY.Umbraco.MediaOrder");
    }

    [Fact]
    public void ContentGuard_MayReferenceShared_Only()
    {
        AssertAllowedPackageReferences(
            typeof(ContentGuardConstants).Assembly,
            selfName: "UMBFY.Umbraco.ContentGuard");
    }

    /// <summary>
    /// ADR-0019 D1. Property Rules is a free standalone community package: installing it
    /// must never pull in the Hub, licensing or portal connectivity. It is the only
    /// extension in this repository allowed — and required — to reference no UMBFY assembly
    /// at all, including Shared. If someone reaches for Shared's helpers here, this fails
    /// rather than quietly shipping a Hub dependency to every community install.
    /// </summary>
    [Fact]
    public void PropertyRules_MustNotReferenceAnyUmbfyAssembly()
    {
        string[] referenced = typeof(PropertyRulesConstants).Assembly
            .GetReferencedAssemblies()
            .Select(name => name.Name!)
            .Where(name => name.StartsWith("UMBFY.", StringComparison.Ordinal)
                           && name != "UMBFY.Umbraco.PropertyRules")
            .ToArray();

        Assert.Empty(referenced);
    }

    /// <summary>
    /// The engine is pure: the domain and evaluation namespaces must not reach for
    /// persistence, the Management API or the backoffice. That is what lets the same
    /// evaluator run in a unit test, in the publish validator and against the shared
    /// client/server fixtures without an Umbraco host.
    /// </summary>
    [Fact]
    public void PropertyRules_DomainAndEvaluation_DoNotDependOnPersistenceOrApi()
    {
        TestResult result = Types.InAssembly(typeof(PropertyRulesConstants).Assembly)
            .That()
            .ResideInNamespaceStartingWith("UMBFY.Umbraco.PropertyRules.Domain")
            .Or()
            .ResideInNamespaceStartingWith("UMBFY.Umbraco.PropertyRules.Evaluation")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.PropertyRules.Persistence",
                "UMBFY.Umbraco.PropertyRules.Api",
                "UMBFY.Umbraco.PropertyRules.Caching",
                "NPoco",
                "Umbraco.Cms.Infrastructure.Persistence",
                "Microsoft.AspNetCore.Mvc")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void EnvironmentManager_MayReferenceShared_Only()
    {
        AssertAllowedPackageReferences(
            typeof(EnvironmentManagerConstants).Assembly,
            selfName: "UMBFY.Umbraco.EnvironmentManager");
    }

    [Fact]
    public void EnvironmentManager_Domain_DoesNotDependOnApiOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(EnvironmentManagerConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Domain")
            .Or()
            .ResideInNamespace("UMBFY.Umbraco.EnvironmentManager.Contracts")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.EnvironmentManager.Api",
                "UMBFY.Umbraco.EnvironmentManager.Persistence",
                "NPoco",
                "Umbraco.Cms.Infrastructure.Persistence",
                "Microsoft.AspNetCore.Mvc",
                "UMBFY.Umbraco.Web")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ContentGuard_DomainModel_DoesNotDependOnBackofficeOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(ContentGuardConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.ContentGuard.Dependencies.Model")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Infrastructure",
                "Umbraco.Cms.Web.Common",
                "UMBFY.Umbraco.Web")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ContentGuard_Engine_DoesNotDependOnPersistenceOrIndexing()
    {
        TestResult result = Types.InAssembly(typeof(ContentGuardConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.ContentGuard.Dependencies.Engine")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Umbraco.Cms.Infrastructure.Persistence",
                "Umbraco.Cms.Infrastructure.Examine",
                "Microsoft.EntityFrameworkCore",
                "UMBFY.Umbraco.ContentGuard.Dependencies.Index")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ContentGuard_DomainModel_DoesNotDependOnIndexPersistence()
    {
        TestResult result = Types.InAssembly(typeof(ContentGuardConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.ContentGuard.Dependencies.Model")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.ContentGuard.Dependencies.Index",
                "NPoco",
                "Umbraco.Cms.Infrastructure.Persistence")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ContentGuard_Index_DoesNotDependOnWhereUsedOrApi()
    {
        TestResult result = Types.InAssembly(typeof(ContentGuardConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.ContentGuard.Dependencies.Index")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.ContentGuard.WhereUsed",
                "UMBFY.Umbraco.ContentGuard.Api",
                "UMBFY.Umbraco.ContentGuard.SafeDelete",
                "UMBFY.Umbraco.ContentGuard.PublishGuard",
                "UMBFY.Umbraco.ContentGuard.ContentHealth",
                "UMBFY.Umbraco.ContentGuard.Impact")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ContentGuard_Findings_DoesNotDependOnApiOrLifecycleGuards()
    {
        TestResult result = Types.InAssembly(typeof(ContentGuardConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.ContentGuard.Findings")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.ContentGuard.Api",
                "UMBFY.Umbraco.ContentGuard.SafeDelete",
                "UMBFY.Umbraco.ContentGuard.PublishGuard",
                "UMBFY.Umbraco.ContentGuard.ContentHealth",
                "UMBFY.Umbraco.ContentGuard.Impact",
                "UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence",
                "NPoco")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ContentGuard_ContentHealth_DoesNotDependOnLifecycleGuardsOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(ContentGuardConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.ContentGuard.ContentHealth")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.ContentGuard.Api",
                "UMBFY.Umbraco.ContentGuard.SafeDelete",
                "UMBFY.Umbraco.ContentGuard.PublishGuard",
                "UMBFY.Umbraco.ContentGuard.Impact",
                "UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence",
                "NPoco")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ContentGuard_Impact_DoesNotDependOnLifecycleGuardsOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(ContentGuardConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.ContentGuard.Impact")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.ContentGuard.Api",
                "UMBFY.Umbraco.ContentGuard.SafeDelete",
                "UMBFY.Umbraco.ContentGuard.PublishGuard",
                "UMBFY.Umbraco.ContentGuard.ContentHealth",
                "UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence",
                "NPoco")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ContentGuard_WhereUsed_DoesNotDependOnIndexPersistence()
    {
        TestResult result = Types.InAssembly(typeof(ContentGuardConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.ContentGuard.WhereUsed")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence",
                "NPoco")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ContentGuard_Policy_DoesNotDependOnApiOrPersistence()
    {
        TestResult result = Types.InAssembly(typeof(ContentGuardConstants).Assembly)
            .That()
            .ResideInNamespace("UMBFY.Umbraco.ContentGuard.Policy")
            .ShouldNot()
            .HaveDependencyOnAny(
                "UMBFY.Umbraco.ContentGuard.Api",
                "UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence",
                "NPoco")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ContentStudio_MayReferenceShared_Only()
    {
        // Prefer ContentStudio_MayReferenceSharedAndAiAbstractions_Only for the AI family allow-list.
        AssertAllowedPackageReferences(
            typeof(ContentStudioConstants).Assembly,
            selfName: "UMBFY.Umbraco.ContentStudio");
    }

    [Fact]
    public void Collaboration_MayReferenceShared_Only()
    {
        AssertAllowedPackageReferences(
            typeof(CollaborationConstants).Assembly,
            selfName: "UMBFY.Umbraco.Collaboration");
    }

    [Fact]
    public void Hub_DoesNotReferenceOtherExtensionAssemblies()
    {
        string[] referenced = typeof(HubConstants).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .Where(name => name.StartsWith("UMBFY.Umbraco.", StringComparison.Ordinal)
                           && name != "UMBFY.Umbraco.Hub")
            .ToArray();

        Assert.DoesNotContain(referenced, name => name != "UMBFY.Umbraco.Shared");
    }

    [Fact]
    public void Hub_DependsOnShared_NotPackageImplementations()
    {
        string[] referenced = typeof(HubConstants).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .ToArray();

        Assert.Contains("UMBFY.Umbraco.Shared", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.MediaOrder", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Collaboration", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.ContentGuard", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.EnvironmentManager", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.ContentStudio", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Web", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Core", referenced);
    }

    [Theory]
    [InlineData("Collaboration")]
    [InlineData("ContentGuard")]
    [InlineData("ContentStudio")]
    [InlineData("EnvironmentManager")]
    [InlineData("MediaOrder")]
    [InlineData("StarterKit")]
    public void EveryExtensionPackage_InstallsTheHub(string name)
    {
        // The Hub ships with every package as a NuGet dependency (the project reference packs as one), while the
        // package's code may still use Shared contracts only (see AssertAllowedPackageReferences).
        string csproj = Path.Combine(FindRepoRoot(), "src", "Extensions", name, $"UMBFY.Umbraco.{name}", $"UMBFY.Umbraco.{name}.csproj");
        string xml = File.ReadAllText(csproj);

        Assert.Contains(@"<ProjectReference Include=""..\..\Hub\UMBFY.Umbraco.Hub\UMBFY.Umbraco.Hub.csproj"" />", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("ReferenceOutputAssembly", xml, StringComparison.Ordinal); // would drop Hub from the nuspec
    }

    private static string FindRepoRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Could not locate the repository root.");
    }

    [Fact]
    public void ContentStudio_MayReferenceSharedAndAiAbstractions_Only()
    {
        string[] referenced = typeof(ContentStudioConstants).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .Where(name => name.StartsWith("UMBFY.Umbraco.", StringComparison.Ordinal)
                           && name != "UMBFY.Umbraco.ContentStudio")
            .ToArray();

        Assert.Contains("UMBFY.Umbraco.Shared", referenced);
        Assert.Contains("UMBFY.Umbraco.ContentStudio.AI.Abstractions", referenced);
        Assert.DoesNotContain(referenced, name => name.StartsWith("UMBFY.Umbraco.ContentStudio.AI.", StringComparison.Ordinal)
                                                   && name != "UMBFY.Umbraco.ContentStudio.AI.Abstractions");
        Assert.DoesNotContain("UMBFY.Umbraco.Hub", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.StarterKit", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Web", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Core", referenced);
    }

    [Fact]
    public void ContentStudioAiAbstractions_DoesNotReferenceContentStudioOrProviders()
    {
        string[] referenced = typeof(UMBFY.Umbraco.ContentStudio.AI.Abstractions.ContentStudioAiContractVersions)
            .Assembly
            .GetReferencedAssemblies()
            .Select(name => name.Name!)
            .Where(name => name.StartsWith("UMBFY.Umbraco.", StringComparison.Ordinal))
            .ToArray();

        Assert.Empty(referenced);
    }

    [Fact]
    public void ContentStudioAiOpenAi_ReferencesOnlyAiAbstractions()
    {
        string[] referenced = typeof(UMBFY.Umbraco.ContentStudio.AI.OpenAI.OpenAiProviderConstants)
            .Assembly
            .GetReferencedAssemblies()
            .Select(name => name.Name!)
            .Where(name => name.StartsWith("UMBFY.Umbraco.", StringComparison.Ordinal))
            .ToArray();

        Assert.Equal(["UMBFY.Umbraco.ContentStudio.AI.Abstractions"], referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.ContentStudio", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Shared", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Hub", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.StarterKit", referenced);
    }

    [Theory]
    [InlineData(typeof(UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible.CompatibleProviderConstants))]
    [InlineData(typeof(UMBFY.Umbraco.ContentStudio.AI.OpenRouter.OpenRouterProviderConstants))]
    public void ContentStudioAiProvider_ReferencesOnlyAiAbstractions(Type provider)
    {
        string[] referenced = provider
            .Assembly
            .GetReferencedAssemblies()
            .Select(name => name.Name!)
            .Where(name => name.StartsWith("UMBFY.Umbraco.", StringComparison.Ordinal))
            .ToArray();

        Assert.Equal(["UMBFY.Umbraco.ContentStudio.AI.Abstractions"], referenced);
    }

    [Fact]
    public void ContentStudio_DoesNotReferenceOpenAiProvider()
    {
        string[] referenced = typeof(ContentStudioConstants).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .ToArray();

        Assert.DoesNotContain("UMBFY.Umbraco.ContentStudio.AI.OpenAI", referenced);
    }

    [Theory]
    [InlineData("ContentStudio/UMBFY.Umbraco.ContentStudio", "UMBFY.Umbraco.ContentStudio")]
    [InlineData("ContentStudio/UMBFY.Umbraco.ContentStudio.AI.Abstractions", "UMBFY.Umbraco.ContentStudio.AI.Abstractions")]
    [InlineData("ContentStudio/UMBFY.Umbraco.ContentStudio.AI.OpenAI", "UMBFY.Umbraco.ContentStudio.AI.OpenAI")]
    [InlineData("ContentStudio/UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible", "UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible")]
    [InlineData("ContentStudio/UMBFY.Umbraco.ContentStudio.AI.OpenRouter", "UMBFY.Umbraco.ContentStudio.AI.OpenRouter")]
    public void ContentStudioFamily_DoesNotReferenceUmbracoAi(string relativeProjectDir, string assemblyName)
    {
        // ADR-0023: study Umbraco.AI as a reference only — never depend on it.
        string repoRoot = FindRepoRoot();
        string csproj = Path.Combine(repoRoot, "src", "Extensions", relativeProjectDir, $"{Path.GetFileName(relativeProjectDir)}.csproj");
        Assert.True(File.Exists(csproj), $"Missing project file: {csproj}");

        string xml = File.ReadAllText(csproj);
        Assert.DoesNotContain("Umbraco.AI", xml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Umbraco.Cms.AI", xml, StringComparison.OrdinalIgnoreCase);

        System.Reflection.Assembly assembly = assemblyName switch
        {
            "UMBFY.Umbraco.ContentStudio" => typeof(ContentStudioConstants).Assembly,
            "UMBFY.Umbraco.ContentStudio.AI.Abstractions" =>
                typeof(UMBFY.Umbraco.ContentStudio.AI.Abstractions.ContentStudioAiContractVersions).Assembly,
            "UMBFY.Umbraco.ContentStudio.AI.OpenAI" =>
                typeof(UMBFY.Umbraco.ContentStudio.AI.OpenAI.OpenAiProviderConstants).Assembly,
            "UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible" =>
                typeof(UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible.CompatibleProviderConstants).Assembly,
            "UMBFY.Umbraco.ContentStudio.AI.OpenRouter" =>
                typeof(UMBFY.Umbraco.ContentStudio.AI.OpenRouter.OpenRouterProviderConstants).Assembly,
            _ => throw new InvalidOperationException($"Unknown assembly {assemblyName}"),
        };

        string[] referenced = assembly.GetReferencedAssemblies().Select(n => n.Name!).ToArray();
        Assert.DoesNotContain(referenced, name =>
            name.Contains("Umbraco.AI", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Umbraco.Cms.AI", StringComparison.OrdinalIgnoreCase));
    }

    private static void AssertAllowedPackageReferences(System.Reflection.Assembly assembly, string selfName)
    {
        // Packages install Hub as a NuGet dependency but their code may use Shared contracts only, so a Hub
        // assembly reference (any Hub type used) fails here.
        // Content Studio may also reference ContentStudio.AI.Abstractions (ADR-0027 family contract).
        string[] allowed = selfName == "UMBFY.Umbraco.ContentStudio"
            ? ["UMBFY.Umbraco.Shared", "UMBFY.Umbraco.ContentStudio.AI.Abstractions"]
            : ["UMBFY.Umbraco.Shared"];
        string[] referenced = assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .Where(name => name.StartsWith("UMBFY.Umbraco.", StringComparison.Ordinal)
                           && name != selfName)
            .ToArray();

        Assert.All(referenced, name => Assert.Contains(name, allowed));
        Assert.DoesNotContain("UMBFY.Umbraco.Hub", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.MediaOrder", referenced.Where(n => n != selfName));
        Assert.DoesNotContain("UMBFY.Umbraco.Collaboration", referenced.Where(n => n != selfName));
        Assert.DoesNotContain("UMBFY.Umbraco.ContentGuard", referenced.Where(n => n != selfName));
        Assert.DoesNotContain("UMBFY.Umbraco.EnvironmentManager", referenced.Where(n => n != selfName));
        Assert.DoesNotContain("UMBFY.Umbraco.StarterKit", referenced.Where(n => n != selfName));
        Assert.DoesNotContain("UMBFY.Umbraco.ContentStudio", referenced.Where(n => n != selfName));
        Assert.DoesNotContain("UMBFY.Umbraco.Web", referenced);
        Assert.DoesNotContain("UMBFY.Umbraco.Core", referenced);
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
