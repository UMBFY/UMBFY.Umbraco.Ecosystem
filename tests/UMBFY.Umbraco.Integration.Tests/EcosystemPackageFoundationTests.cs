using System.Text.Json;
using UMBFY.Umbraco.MediaOrder;
using UMBFY.Umbraco.MediaOrder.Composers;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.Integration.Tests;

public sealed class EcosystemPackageFoundationTests
{
    [Fact]
    public void MediaOrderComposer_IsDiscoverableFromThePackageAssembly()
    {
        Type[] composers = typeof(MediaOrderComposer).Assembly.GetTypes()
            .Where(type => typeof(IComposer).IsAssignableFrom(type) && type is { IsAbstract: false, IsInterface: false })
            .ToArray();

        Assert.Contains(typeof(MediaOrderComposer), composers);
    }

    [Fact]
    public void WebHost_LoadsMediaOrderAssembly()
    {
        Assert.Contains(
            typeof(Program).Assembly.GetReferencedAssemblies(),
            name => name.Name == "UMBFY.Umbraco.MediaOrder");
    }

    [Fact]
    public void MediaOrderMarketplaceMetadata_MatchesPackageIdentity()
    {
        string path = Path.Combine(RepoRoot.Find(), "src", "Extensions", "MediaOrder", "umbraco-marketplace.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal("Media Order for Umbraco", document.RootElement.GetProperty("Title").GetString());
        Assert.Equal(MediaOrderConstants.PackageTitle, document.RootElement.GetProperty("Title").GetString());
    }

    [Fact]
    public void MediaOrderPackageJson_UsesRequiredStaticAssetPath()
    {
        string path = Path.Combine(
            RepoRoot.Find(),
            "src",
            "Extensions",
            "MediaOrder",
            "UMBFY.Umbraco.MediaOrder",
            "Client",
            "public",
            "umbraco-package.json");

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement bundle = document.RootElement.GetProperty("extensions")[0];
        Assert.Equal("bundle", bundle.GetProperty("type").GetString());
        Assert.Equal("/App_Plugins/UMBFY.MediaOrder/umbfy-media-order.js", bundle.GetProperty("js").GetString());
        Assert.Equal(MediaOrderConstants.PackageId, document.RootElement.GetProperty("id").GetString());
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
