using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Packaging;

public sealed class PackageMetadataTests
{
    [Fact]
    public void Csproj_Declares_Rc_Version_And_Package_Identity()
    {
        string csproj = FindCsproj();
        string xml = File.ReadAllText(csproj);
        Assert.Contains("<PackageId>UMBFY.Umbraco.EnvironmentManager</PackageId>", xml, StringComparison.Ordinal);
        Assert.Contains("<Version>1.0.0-rc.1</Version>", xml, StringComparison.Ordinal);
        Assert.Contains("<PackageIcon>icon.png</PackageIcon>", xml, StringComparison.Ordinal);
        Assert.Contains("<PackageReadmeFile>README.md</PackageReadmeFile>", xml, StringComparison.Ordinal);
        Assert.Contains("<IsPackable>true</IsPackable>", xml, StringComparison.Ordinal);
    }

    [Fact]
    public void Icon_And_Readme_Exist_For_Pack()
    {
        string root = FindExtensionRoot();
        Assert.True(File.Exists(Path.Combine(root, "UMBFY.Umbraco.EnvironmentManager", "icon.png")));
        Assert.True(File.Exists(Path.Combine(root, "README.md")));
        Assert.True(File.Exists(Path.Combine(root, "CHANGELOG.md")));
        Assert.True(File.Exists(Path.Combine(root, "umbraco-marketplace.json")));
    }

    [Fact]
    public void Private_Signing_Key_Is_Not_Under_Packable_Project()
    {
        string projectDir = Path.Combine(FindExtensionRoot(), "UMBFY.Umbraco.EnvironmentManager");
        string[] privateKeys = Directory.GetFiles(projectDir, "*private*.pem", SearchOption.AllDirectories);
        Assert.Empty(privateKeys);
    }

    [Fact]
    public void Marketplace_Json_Is_Valid_Minimal_Schema()
    {
        string path = Path.Combine(FindExtensionRoot(), "umbraco-marketplace.json");
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal("UMBFY Environment Manager", doc.RootElement.GetProperty("Title").GetString());
        Assert.Equal("Developer Tools", doc.RootElement.GetProperty("Category").GetString());
        Assert.True(doc.RootElement.TryGetProperty("Screenshots", out _));
    }

    private static string FindCsproj()
    {
        string root = FindExtensionRoot();
        return Path.Combine(root, "UMBFY.Umbraco.EnvironmentManager", "UMBFY.Umbraco.EnvironmentManager.csproj");
    }

    private static string FindExtensionRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.EnvironmentManager", "UMBFY.Umbraco.EnvironmentManager.csproj")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate EnvironmentManager extension root.");
    }
}
