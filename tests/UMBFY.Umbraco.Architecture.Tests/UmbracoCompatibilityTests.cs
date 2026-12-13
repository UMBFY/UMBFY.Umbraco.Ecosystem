using System.Xml.Linq;
using Xunit;

namespace UMBFY.Umbraco.Architecture.Tests;

public sealed class UmbracoCompatibilityTests
{
    [Fact]
    public void DirectoryBuildProps_DeclareUmbraco17And18PackageSupport()
    {
        XDocument document = XDocument.Load(Path.Combine(FindRepoRoot(), "Directory.Build.props"));
        Dictionary<string, string> properties = document.Root!
            .Elements()
            .Where(element => element.Name.LocalName == "PropertyGroup")
            .SelectMany(group => group.Elements())
            .Where(element => element.Name.LocalName is "UmbracoChannel" or "Umbraco17HostVersion" or "Umbraco18HostVersion"
                or "UmbracoPackageMinVersion" or "UmbracoPackageMaxExclusiveVersion")
            .ToDictionary(element => element.Name.LocalName, element => element.Value.Trim(), StringComparer.Ordinal);

        Assert.Equal("18", properties["UmbracoChannel"]);
        Assert.Equal("17.9.0", properties["Umbraco17HostVersion"]);
        Assert.Equal("18.4.0", properties["Umbraco18HostVersion"]);
        Assert.Equal("17.0.0", properties["UmbracoPackageMinVersion"]);
        Assert.Equal("19.0.0", properties["UmbracoPackageMaxExclusiveVersion"]);
    }

    /// <summary>
    /// The channel pins live in two files: Directory.Build.props (the build) and build/ChannelVersions.props
    /// (imported by Directory.Packages.props, so central package versions never depend on import order). Bumping one
    /// and not the other resolves one Umbraco version while pinning another's dependencies, which fails restore with
    /// NU1109 rather than anything legible.
    /// </summary>
    [Fact]
    public void BothChannelPinFiles_DeclareTheSameHostVersions()
    {
        Dictionary<string, string> build = HostVersions("Directory.Build.props");
        Dictionary<string, string> channels = HostVersions(Path.Combine("build", "ChannelVersions.props"));

        Assert.Equal(build["Umbraco17HostVersion"], channels["Umbraco17HostVersion"]);
        Assert.Equal(build["Umbraco18HostVersion"], channels["Umbraco18HostVersion"]);
    }

    private static Dictionary<string, string> HostVersions(string relativePath)
    {
        XDocument document = XDocument.Load(Path.Combine(FindRepoRoot(), relativePath));
        return document.Root!
            .Elements()
            .Where(element => element.Name.LocalName == "PropertyGroup")
            .SelectMany(group => group.Elements())
            .Where(element => element.Name.LocalName is "Umbraco17HostVersion" or "Umbraco18HostVersion")
            .ToDictionary(element => element.Name.LocalName, element => element.Value.Trim(), StringComparer.Ordinal);
    }

    [Fact]
    public void PackableExtensions_OverrideUmbracoDependenciesToThe17Through18Range()
    {
        XDocument document = XDocument.Load(Path.Combine(FindRepoRoot(), "Directory.Build.targets"));
        XElement[] updates = document.Root!
            .Elements()
            .Where(element => element.Name.LocalName == "ItemGroup")
            .SelectMany(group => group.Elements())
            .Where(element => element.Name.LocalName == "PackageReference")
            .ToArray();

        Assert.Contains(updates, element => element.Attribute("Update")?.Value == "Umbraco.Cms.Core"
            && element.Attribute("VersionOverride")?.Value.Contains("UmbracoPackageVersionRange", StringComparison.Ordinal) == true);
        Assert.Contains(updates, element => element.Attribute("Update")?.Value == "Umbraco.Cms.Web.Common"
            && element.Attribute("VersionOverride")?.Value.Contains("UmbracoPackageVersionRange", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void ValidationHost_DoesNotReferenceThirdPartyCleanStarterKit()
    {
        string repo = FindRepoRoot();
        XDocument web = XDocument.Load(Path.Combine(repo, "src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj"));
        XDocument packages = XDocument.Load(Path.Combine(repo, "Directory.Packages.props"));

        string[] webPackageRefs = web.Root!
            .Elements()
            .Where(element => element.Name.LocalName == "ItemGroup")
            .SelectMany(group => group.Elements())
            .Where(element => element.Name.LocalName == "PackageReference")
            .Select(element => element.Attribute("Include")?.Value)
            .Where(value => value is not null)
            .Select(value => value!)
            .ToArray();

        Assert.DoesNotContain("Clean", webPackageRefs);

        string[] packageVersions = packages.Root!
            .Elements()
            .Where(element => element.Name.LocalName == "ItemGroup")
            .SelectMany(group => group.Elements())
            .Where(element => element.Name.LocalName == "PackageVersion")
            .Select(element => element.Attribute("Include")?.Value)
            .Where(value => value is not null)
            .Select(value => value!)
            .ToArray();

        Assert.DoesNotContain("Clean", packageVersions);

        string webCsproj = File.ReadAllText(Path.Combine(repo, "src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj"));
        Assert.DoesNotContain("RemoveCleanCaseConflictingViews", webCsproj, StringComparison.Ordinal);
    }

    [Fact]
    public void StarterKit_CleanHostTemplates_ExistForIsolatedValidation()
    {
        string root = Path.Combine(FindRepoRoot(), "tests/StarterKit/CleanHost");
        Assert.True(File.Exists(Path.Combine(root, "Host/Program.Vanilla.cs.template")));
        Assert.True(File.Exists(Path.Combine(root, "Host/Program.Installed.cs.template")));
        Assert.True(File.Exists(Path.Combine(root, "Host/CleanHost.Vanilla.csproj.template")));
        Assert.True(File.Exists(Path.Combine(root, "Host/CleanHost.Installed.csproj.template")));
        Assert.True(File.Exists(Path.Combine(root, "Configuration/appsettings.Validation.json")));
        Assert.True(File.Exists(Path.Combine(root, "Fixtures/expected-baseline.json")));
        Assert.True(File.Exists(Path.Combine(root, "Fixtures/expected-installed.json")));
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not locate the repository root.");
    }
}
