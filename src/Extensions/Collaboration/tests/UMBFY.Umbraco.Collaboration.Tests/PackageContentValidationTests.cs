using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

/// <summary>
/// COL-13 explicit package-content + metadata expectations (runs against repo sources / packed artifacts when present).
/// </summary>
public sealed class PackageContentValidationTests
{
    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found from test base directory.");
    }

    [Fact]
    public void Csproj_Declares_MarketplaceReady_Metadata()
    {
        string csproj = Path.Combine(
            FindRepoRoot(),
            "src",
            "Extensions",
            "Collaboration",
            "UMBFY.Umbraco.Collaboration",
            "UMBFY.Umbraco.Collaboration.csproj");

        Assert.True(File.Exists(csproj));
        string xml = File.ReadAllText(csproj);
        Assert.Contains("<PackageId>UMBFY.Umbraco.Collaboration</PackageId>", xml, StringComparison.Ordinal);
        Assert.Contains("<Title>UMBFY Collaboration for Umbraco</Title>", xml, StringComparison.Ordinal);
        Assert.Contains("<Authors>UMBFY</Authors>", xml, StringComparison.Ordinal);
        Assert.Contains("<Company>UMBFY</Company>", xml, StringComparison.Ordinal);
        Assert.Contains("<PackageLicenseExpression>MIT</PackageLicenseExpression>", xml, StringComparison.Ordinal);
        Assert.Contains("<PackageIcon>icon.png</PackageIcon>", xml, StringComparison.Ordinal);
        Assert.Contains("<PackageReadmeFile>README.md</PackageReadmeFile>", xml, StringComparison.Ordinal);
        Assert.Contains("<PackageProjectUrl>https://www.umbfy.com</PackageProjectUrl>", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("github", xml, StringComparison.OrdinalIgnoreCase);
        // Preview releases use their numeric package version for assemblies; validate every release,
        // rather than pinning this test to an earlier package version.
        XDocument project = XDocument.Parse(xml);
        string version = project.Descendants("Version").Single().Value;
        string expectedAssemblyVersion = version.Split('-')[0] + ".0";
        Assert.Equal(expectedAssemblyVersion, project.Descendants("AssemblyVersion").Single().Value);
        Assert.Equal(expectedAssemblyVersion, project.Descendants("FileVersion").Single().Value);
        Assert.Contains("umbraco-marketplace", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void Consumer_Docs_Exist()
    {
        string root = Path.Combine(FindRepoRoot(), "src", "Extensions", "Collaboration");
        string[] required =
        [
            "README.md",
            "CHANGELOG.md",
            "umbraco-marketplace.json",
            "docs/installation.md",
            "docs/configuration.md",
            "docs/user-guide.md",
            "docs/redis.md",
            "docs/multi-node.md",
            "docs/privacy-security.md",
            "docs/troubleshooting.md",
            "docs/compatibility.md",
            "docs/upgrade.md",
            "docs/uninstall.md",
        ];

        foreach (string relative in required)
        {
            Assert.True(File.Exists(Path.Combine(root, relative)), $"Missing {relative}");
        }

        string upgrade = File.ReadAllText(Path.Combine(root, "docs", "upgrade.md"));
        Assert.Contains("NOT APPLICABLE", upgrade, StringComparison.Ordinal);
    }

    [Fact]
    public void Marketplace_Json_Is_Complete()
    {
        string path = Path.Combine(
            FindRepoRoot(),
            "src",
            "Extensions",
            "Collaboration",
            "umbraco-marketplace.json");

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement root = doc.RootElement;
        Assert.Equal("UMBFY Collaboration for Umbraco", root.GetProperty("Title").GetString());
        Assert.Equal("Editor Tools", root.GetProperty("Category").GetString());
        Assert.Equal("SemVer", root.GetProperty("VersionDependencyMode").GetString());
        Assert.Equal("UMBFY", root.GetProperty("AuthorDetails").GetProperty("Name").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("Description").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("DocumentationUrl").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("IssueTrackerUrl").GetString()));
        Assert.True(root.GetProperty("LicenseTypes").GetArrayLength() > 0);
        Assert.True(root.GetProperty("Tags").GetArrayLength() > 0);
    }

    [Fact]
    public void Packed_Nupkg_When_Present_Is_Content_Clean()
    {
        string packageDir = Path.Combine(FindRepoRoot(), "artifacts", "packages", "Collaboration");
        if (!Directory.Exists(packageDir))
        {
            return; // pack gate runs in CI / distribution scripts
        }

        string? nupkg = Directory.EnumerateFiles(packageDir, "UMBFY.Umbraco.Collaboration*.nupkg")
            .Where(p => !p.EndsWith(".snupkg", StringComparison.OrdinalIgnoreCase)
                        && !p.Contains(".symbols.", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();

        if (nupkg is null)
        {
            return;
        }

        using ZipArchive archive = ZipFile.OpenRead(nupkg);
        string[] names = archive.Entries.Select(e => e.FullName.Replace('\\', '/')).ToArray();

        Assert.Contains(names, n => n.Equals("README.md", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(names, n => n.Equals("icon.png", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(names, n => n.EndsWith("UMBFY.Umbraco.Collaboration.dll", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(names, n => n.EndsWith("App_Plugins/UMBFY.Collaboration/umbraco-package.json", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(names, n => n.EndsWith("App_Plugins/UMBFY.Collaboration/umbfy-collaboration.js", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(names, n => n.EndsWith(".js.map", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(names, n => n.Contains("/bin/", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(names, n => n.Contains("/obj/", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(names, n => n.Contains("/Client/", StringComparison.OrdinalIgnoreCase));

        ZipArchiveEntry? nuspecEntry = archive.Entries.FirstOrDefault(e => e.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(nuspecEntry);
        using Stream stream = nuspecEntry!.Open();
        XDocument nuspec = XDocument.Load(stream);
        XNamespace ns = nuspec.Root!.GetDefaultNamespace();
        XElement metadata = nuspec.Root.Element(ns + "metadata")!;
        Assert.Equal("UMBFY.Umbraco.Collaboration", metadata.Element(ns + "id")!.Value);
        Assert.Contains("UMBFY", metadata.Element(ns + "authors")!.Value, StringComparison.Ordinal);
        Assert.NotNull(metadata.Element(ns + "repository"));
        Assert.Equal("git", metadata.Element(ns + "repository")!.Attribute("type")!.Value);
    }

    [Fact]
    public void Assembly_Informational_Identity_Matches_Package()
    {
        Assembly assembly = typeof(CollaborationConstants).Assembly;
        Assert.Equal("UMBFY.Umbraco.Collaboration", assembly.GetName().Name);
        Assert.Equal("UMBFY.Umbraco.Collaboration", CollaborationConstants.PackageId);
        Assert.Equal("UMBFY Collaboration for Umbraco", CollaborationConstants.PackageTitle);
    }
}
