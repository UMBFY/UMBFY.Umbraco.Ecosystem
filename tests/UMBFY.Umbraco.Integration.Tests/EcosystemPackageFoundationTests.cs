using System.Text.Json;
using UMBFY.Umbraco.Collaboration;
using UMBFY.Umbraco.Collaboration.Composers;
using UMBFY.Umbraco.Collaboration.HubRegistration;
using UMBFY.Umbraco.ContentGuard;
using UMBFY.Umbraco.ContentGuard.Composers;
using UMBFY.Umbraco.ContentGuard.HubRegistration;
using UMBFY.Umbraco.EnvironmentManager;
using UMBFY.Umbraco.EnvironmentManager.Composers;
using UMBFY.Umbraco.EnvironmentManager.HubRegistration;
using UMBFY.Umbraco.Hub;
using UMBFY.Umbraco.Hub.Composers;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.MediaOrder;
using UMBFY.Umbraco.MediaOrder.Composers;
using UMBFY.Umbraco.MediaOrder.HubRegistration;
using UMBFY.Umbraco.Shared.PackageRegistry;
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
    public void CollaborationComposer_IsDiscoverableFromThePackageAssembly()
    {
        Type[] composers = typeof(CollaborationComposer).Assembly.GetTypes()
            .Where(type => typeof(IComposer).IsAssignableFrom(type) && type is { IsAbstract: false, IsInterface: false })
            .ToArray();

        Assert.Contains(typeof(CollaborationComposer), composers);
    }

    [Fact]
    public void HubComposer_IsDiscoverableFromThePackageAssembly()
    {
        Type[] composers = typeof(HubComposer).Assembly.GetTypes()
            .Where(type => typeof(IComposer).IsAssignableFrom(type) && type is { IsAbstract: false, IsInterface: false })
            .ToArray();

        Assert.Contains(typeof(HubComposer), composers);
    }

    [Fact]
    public void ContentGuardComposer_IsDiscoverableFromThePackageAssembly()
    {
        Type[] composers = typeof(ContentGuardComposer).Assembly.GetTypes()
            .Where(type => typeof(IComposer).IsAssignableFrom(type) && type is { IsAbstract: false, IsInterface: false })
            .ToArray();

        Assert.Contains(typeof(ContentGuardComposer), composers);
    }

    [Fact]
    public void EnvironmentManagerComposer_IsDiscoverableFromThePackageAssembly()
    {
        Type[] composers = typeof(EnvironmentManagerComposer).Assembly.GetTypes()
            .Where(type => typeof(IComposer).IsAssignableFrom(type) && type is { IsAbstract: false, IsInterface: false })
            .ToArray();

        Assert.Contains(typeof(EnvironmentManagerComposer), composers);
    }

    [Fact]
    public void WebHost_LoadsExtensionAssemblies()
    {
        string[] referenced = typeof(Program).Assembly.GetReferencedAssemblies()
            .Select(name => name.Name!)
            .ToArray();

        Assert.Contains("UMBFY.Umbraco.MediaOrder", referenced);
        Assert.Contains("UMBFY.Umbraco.Collaboration", referenced);
        Assert.Contains("UMBFY.Umbraco.ContentGuard", referenced);
        Assert.Contains("UMBFY.Umbraco.EnvironmentManager", referenced);
        Assert.Contains("UMBFY.Umbraco.Hub", referenced);
    }

    [Fact]
    public void ExistingUmbfyPackages_RegisterIntoSharedRegistry()
    {
        IUmbfyPackageRegistry registry = new UmbfyPackageRegistry(
        [
            new MediaOrderUmbfyPackage(),
            new CollaborationUmbfyPackage(),
            new ContentGuardUmbfyPackage(),
            new EnvironmentManagerUmbfyPackage(),
            new HubUmbfyPackage(),
        ]);

        Assert.Equal(5, registry.Count);
        Assert.NotNull(registry.GetById(MediaOrderConstants.PackageId));
        Assert.NotNull(registry.GetById(CollaborationConstants.PackageId));
        Assert.NotNull(registry.GetById(ContentGuardConstants.PackageId));
        Assert.NotNull(registry.GetById(EnvironmentManagerConstants.PackageId));
        Assert.NotNull(registry.GetById(HubConstants.PackageId));
        Assert.All(registry.GetAll(), package => Assert.False(string.IsNullOrWhiteSpace(package.Version)));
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
    public void CollaborationMarketplaceMetadata_MatchesPackageIdentity()
    {
        string path = Path.Combine(RepoRoot.Find(), "src", "Extensions", "Collaboration", "umbraco-marketplace.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(CollaborationConstants.PackageTitle, document.RootElement.GetProperty("Title").GetString());
    }

    [Fact]
    public void EnvironmentManagerMarketplaceMetadata_MatchesPackageIdentity()
    {
        string path = Path.Combine(RepoRoot.Find(), "src", "Extensions", "EnvironmentManager", "umbraco-marketplace.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(EnvironmentManagerConstants.PackageTitle, document.RootElement.GetProperty("Title").GetString());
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
    public void EnvironmentManagerPackageJson_UsesRequiredStaticAssetPath()
    {
        string path = Path.Combine(
            RepoRoot.Find(),
            "src",
            "Extensions",
            "EnvironmentManager",
            "UMBFY.Umbraco.EnvironmentManager",
            "Client",
            "public",
            "umbraco-package.json");

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(EnvironmentManagerConstants.PackageId, document.RootElement.GetProperty("id").GetString());
        JsonElement bundle = document.RootElement.GetProperty("extensions")[0];
        Assert.Equal("bundle", bundle.GetProperty("type").GetString());
        Assert.Equal("/App_Plugins/UMBFY.EnvironmentManager/umbfy-environment-manager.js", bundle.GetProperty("js").GetString());
    }

    [Fact]
    public void HubPackageJson_UsesRequiredStaticAssetPath()
    {
        string path = Path.Combine(
            RepoRoot.Find(),
            "src",
            "Extensions",
            "Hub",
            "UMBFY.Umbraco.Hub",
            "Client",
            "public",
            "umbraco-package.json");

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(HubConstants.PackageId, document.RootElement.GetProperty("id").GetString());
        JsonElement bundle = document.RootElement.GetProperty("extensions")[0];
        Assert.Equal("bundle", bundle.GetProperty("type").GetString());
        Assert.Equal("/App_Plugins/UMBFY.Hub/umbfy-hub.js", bundle.GetProperty("js").GetString());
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
