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
        Assert.Equal("17.6.2", properties["Umbraco17HostVersion"]);
        Assert.Equal("18.1.1", properties["Umbraco18HostVersion"]);
        Assert.Equal("17.0.0", properties["UmbracoPackageMinVersion"]);
        Assert.Equal("19.0.0", properties["UmbracoPackageMaxExclusiveVersion"]);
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
