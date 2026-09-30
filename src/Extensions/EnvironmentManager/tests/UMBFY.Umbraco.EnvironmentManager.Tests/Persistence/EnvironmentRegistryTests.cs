using System.Reflection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Persistence;

public sealed class EnvironmentRegistryTests
{
    [Fact]
    public async Task InMemoryRegistry_PersistsLocalMetadataOnly()
    {
        var registry = new InMemoryEnvironmentRegistry();
        var created = await registry.RegisterAsync(new EnvironmentRegistrationRequest(
            "Local Dev",
            EnvironmentType.Development,
            new Uri("https://local.example"),
            true));

        var loaded = await registry.GetByIdAsync(created.Id);
        Assert.NotNull(loaded);
        Assert.Equal(created.Id, loaded!.Id);
        Assert.Equal("Local Dev", loaded.Name);
        Assert.Equal(EnvironmentType.Development, loaded.Type);
    }

    [Fact]
    public async Task InMemoryRegistry_AllowsEndpointChangeWithoutChangingIdentity()
    {
        var registry = new InMemoryEnvironmentRegistry();
        var id = Guid.Parse("22222222-2222-2222-2222-222222222222");
        await registry.RegisterAsync(new EnvironmentRegistrationRequest(
            "QA",
            EnvironmentType.Testing,
            new Uri("https://qa-old.example"),
            true,
            id));

        var updated = await registry.UpdateLocalMetadataAsync(
            id,
            "QA",
            EnvironmentType.Testing,
            new Uri("https://qa-new.example"),
            true,
            "tester");

        Assert.NotNull(updated);
        Assert.Equal(id, updated!.Id);
        Assert.Equal("https://qa-new.example/", updated.Endpoint!.AbsoluteUri);
    }

    [Fact]
    public void EnvironmentDto_DoesNotPersistSecrets()
    {
        var names = typeof(EnvironmentDto)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(p => p.Name)
            .ToArray();

        string[] forbidden =
        [
            "Password", "Secret", "Token", "ApiKey", "ConnectionString", "Credential", "ClientSecret"
        ];

        Assert.All(forbidden, fragment =>
            Assert.DoesNotContain(names, name => name.Contains(fragment, StringComparison.OrdinalIgnoreCase)));

        Assert.Contains("Id", names);
        Assert.Contains("Name", names);
        Assert.Contains("EnvironmentType", names);
        Assert.Contains("EndpointUrl", names);
        Assert.Contains("IsEnabled", names);
        Assert.Contains("CreatedUtc", names);
        Assert.Contains("UpdatedUtc", names);
    }

    [Fact]
    public void MigrationPlan_IsPackageScopedAndDeterministic()
    {
        var plan = new EnvironmentManagerPackageMigrationPlan();
        Assert.Equal(EnvironmentManagerConstants.PackageId, plan.PackageId);
        Assert.Equal("environment-manager-registry-v1", plan.FinalState);
        Assert.True(typeof(CreateEnvironmentManagerTables).IsSubclassOf(typeof(global::Umbraco.Cms.Infrastructure.Migrations.AsyncMigrationBase)));
        Assert.True(typeof(EnvironmentManagerPackageMigrationPlan).IsSubclassOf(typeof(global::Umbraco.Cms.Core.Packaging.PackageMigrationPlan)));
    }

    [Fact]
    public void MigrationSource_UsesIdempotentTableCreate()
    {
        string path = Path.Combine(
            FindRepoRoot(),
            "src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/Persistence/EnvironmentManagerPackageMigrationPlan.cs");
        string source = File.ReadAllText(path);
        Assert.Contains("if (!TableExists(EnvironmentManagerConstants.EnvironmentsTableName))", source, StringComparison.Ordinal);
        Assert.Contains("Create.Table<EnvironmentDto>()", source, StringComparison.Ordinal);
        Assert.Contains("environment-manager-registry-v1", source, StringComparison.Ordinal);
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

        throw new InvalidOperationException("Could not locate repository root.");
    }
}
