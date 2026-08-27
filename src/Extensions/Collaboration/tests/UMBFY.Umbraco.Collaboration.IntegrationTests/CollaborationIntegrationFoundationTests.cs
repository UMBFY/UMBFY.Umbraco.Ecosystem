using System.Text.Json;
using UMBFY.Umbraco.Collaboration.Composers;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.IntegrationTests;

public sealed class CollaborationIntegrationFoundationTests
{
    [Fact]
    public void CollaborationComposer_IsDiscoverableFromThePackageAssembly()
    {
        Type[] composers = typeof(CollaborationComposer).Assembly.GetTypes()
            .Where(type => typeof(IComposer).IsAssignableFrom(type) && type is { IsAbstract: false, IsInterface: false })
            .ToArray();

        Assert.Contains(typeof(CollaborationComposer), composers);
    }

    [Fact]
    public void CollaborationPackageJson_UsesRequiredStaticAssetPath()
    {
        string path = Path.Combine(
            RepoRoot.Find(),
            "src",
            "Extensions",
            "Collaboration",
            "UMBFY.Umbraco.Collaboration",
            "Client",
            "public",
            "umbraco-package.json");

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement bundle = document.RootElement.GetProperty("extensions")[0];
        Assert.Equal("bundle", bundle.GetProperty("type").GetString());
        Assert.Equal("/App_Plugins/UMBFY.Collaboration/umbfy-collaboration.js", bundle.GetProperty("js").GetString());
        Assert.Equal(CollaborationConstants.PackageId, document.RootElement.GetProperty("id").GetString());
    }

    [Fact]
    public void CollaborationMarketplaceMetadata_MatchesPackageIdentity()
    {
        string path = Path.Combine(RepoRoot.Find(), "src", "Extensions", "Collaboration", "umbraco-marketplace.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(CollaborationConstants.PackageTitle, document.RootElement.GetProperty("Title").GetString());
    }
}

internal static class RepoRoot
{
    public static string Find()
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
