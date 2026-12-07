using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace UMBFY.Umbraco.Web.Tests;

public sealed class ValidationHostConfigurationTests
{
    [Fact]
    public void AppSettings_DoesNotEnableUnattendedInstallWithEmbeddedCredentials()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Platform", "UMBFY.Umbraco.Web", "appsettings.json")));
        JsonElement unattended = document.RootElement.GetProperty("Umbraco").GetProperty("CMS").GetProperty("Unattended");
        Assert.False(unattended.GetProperty("InstallUnattended").GetBoolean());
        Assert.False(unattended.TryGetProperty("UnattendedUserPassword", out _));
        Assert.False(unattended.TryGetProperty("UnattendedUserEmail", out _));
    }

    [Fact]
    public void SharedAppSettings_DoNotDefineConnectionStrings()
    {
        Assert.False(
            JsonDocument.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Platform", "UMBFY.Umbraco.Web", "appsettings.json")))
                .RootElement.TryGetProperty("ConnectionStrings", out _));
        Assert.False(
            JsonDocument.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Platform", "UMBFY.Umbraco.Web", "appsettings.Development.json")))
                .RootElement.TryGetProperty("ConnectionStrings", out _));
        Assert.False(
            JsonDocument.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Platform", "UMBFY.Umbraco.Web", "appsettings.Umbraco17.json")))
                .RootElement.TryGetProperty("ConnectionStrings", out _));
        Assert.False(
            JsonDocument.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Platform", "UMBFY.Umbraco.Web", "appsettings.Umbraco18.json")))
                .RootElement.TryGetProperty("ConnectionStrings", out _));
    }

    [Fact]
    public void ChannelConnectionStrings_AreDefinedInCodePerChannel()
    {
        Assert.Contains("Umbraco_v17_001.sqlite.db", UMBFY.Umbraco.Web.ChannelConnectionStrings.DefaultSqliteConnectionString("17"), StringComparison.Ordinal);
        Assert.Contains("Umbraco_v18_001.sqlite.db", UMBFY.Umbraco.Web.ChannelConnectionStrings.DefaultSqliteConnectionString("18"), StringComparison.Ordinal);
        Assert.Equal("Microsoft.Data.Sqlite", UMBFY.Umbraco.Web.ChannelConnectionStrings.SqliteProviderName);
        Assert.Equal("Umbraco_v17_001.sqlite.db", UMBFY.Umbraco.Web.ChannelConnectionStrings.DefaultSqliteDatabaseFileName("17"));
        Assert.Equal("Umbraco_v18_001.sqlite.db", UMBFY.Umbraco.Web.ChannelConnectionStrings.DefaultSqliteDatabaseFileName("18"));
    }

    [Fact]
    public void EnsureDefaults_AppliesSqliteWhenConnectionStringMissing()
    {
        ConfigurationBuilder builder = new();
        UMBFY.Umbraco.Web.ChannelConnectionStrings.EnsureDefaults(builder.Build(), builder, "17");
        IConfiguration configuration = builder.Build();
        Assert.Contains("Umbraco_v17_001.sqlite.db", configuration.GetConnectionString("umbracoDbDSN"), StringComparison.Ordinal);
        Assert.Equal("Microsoft.Data.Sqlite", configuration["ConnectionStrings:umbracoDbDSN_ProviderName"]);
    }

    [Fact]
    public void EnsureDefaults_DoesNotOverwriteConfiguredConnectionString()
    {
        ConfigurationBuilder builder = new();
        builder.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:umbracoDbDSN"] = "Server=localhost;Database=Umbraco17;TrustServerCertificate=True",
            ["ConnectionStrings:umbracoDbDSN_ProviderName"] = "Microsoft.Data.SqlClient",
        });
        UMBFY.Umbraco.Web.ChannelConnectionStrings.EnsureDefaults(builder.Build(), builder, "17");
        IConfiguration configuration = builder.Build();
        Assert.Contains("Server=localhost", configuration.GetConnectionString("umbracoDbDSN"), StringComparison.Ordinal);
        Assert.Equal("Microsoft.Data.SqlClient", configuration["ConnectionStrings:umbracoDbDSN_ProviderName"]);
    }

    [Fact]
    public void IsSqlite_DetectsSqlServerProvider()
    {
        Assert.False(UMBFY.Umbraco.Web.ChannelConnectionStrings.IsSqlite(
            "Server=localhost;Database=Umbraco17;",
            "Microsoft.Data.SqlClient"));
        Assert.True(UMBFY.Umbraco.Web.ChannelConnectionStrings.IsSqlite(
            UMBFY.Umbraco.Web.ChannelConnectionStrings.DefaultSqliteConnectionString("17"),
            "Microsoft.Data.Sqlite"));
    }

    [Fact]
    public void ChannelFile_DoesNotOverrideEnvironmentOrCommandLine()
    {
        string root = Path.Combine(Path.GetTempPath(), "umbfy-channel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "appsettings.Umbraco17.json"), """
                {
                  "Umbraco": { "CMS": { "WebRouting": { "UmbracoApplicationUrl": "https://localhost:44372/" } } }
                }
                """);
            ConfigurationManager configuration = new();
            configuration.SetBasePath(root);
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Umbraco:CMS:WebRouting:UmbracoApplicationUrl"] = "http://127.0.0.1:8085/",
            });
            UMBFY.Umbraco.Web.ValidationHostConfiguration.ApplyChannelFiles(
                configuration,
                "17",
                ["Umbraco:CMS:WebRouting:UmbracoApplicationUrl=http://127.0.0.1:44373/"]);
            Assert.Equal("http://127.0.0.1:44373/", configuration["Umbraco:CMS:WebRouting:UmbracoApplicationUrl"]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void SecretFiles_BecomeConfiguration()
    {
        string root = Path.Combine(Path.GetTempPath(), "umbfy-secrets-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "ConnectionStrings__umbracoDbDSN"), "Server=sql;Database=umbfy");
            ConfigurationManager configuration = new();
            configuration.SetBasePath(root);
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["UMBFY_SECRETS_DIR"] = root });
            UMBFY.Umbraco.Web.ValidationHostConfiguration.ApplyChannelFiles(configuration, "17", []);
            Assert.Equal("Server=sql;Database=umbfy", configuration.GetConnectionString("umbracoDbDSN"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ProductionBuild_CanLeaveTheDockerE2eControlSurfaceOut()
    {
        string project = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Platform", "UMBFY.Umbraco.Web", "UMBFY.Umbraco.Web.csproj"));
        Assert.Contains("<Compile Remove=\"DockerE2e/**\" />", project, StringComparison.Ordinal);
        string dockerfile = File.ReadAllText(Path.Combine(FindRepoRoot(), "deploy", "docker", "Dockerfile"));
        Assert.Contains("-p:IncludeDockerE2e=false", dockerfile, StringComparison.Ordinal);
        Assert.Contains("ASPNETCORE_ENVIRONMENT=Production", dockerfile, StringComparison.Ordinal);
    }

    [Fact]
    public void WebProject_UsesUmbfyStarterKitInsteadOfThirdPartyClean()
    {
        // SK-00.1: the validation host starts from a clean Umbraco baseline with the UMBFY Starter Kit; the
        // third-party "Clean" starter kit is not referenced (its schema/templates would collide with the kit's).
        string project = File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Platform", "UMBFY.Umbraco.Web", "UMBFY.Umbraco.Web.csproj"));
        Assert.DoesNotContain("PackageReference Include=\"Clean\"", project, StringComparison.Ordinal);
        Assert.Contains(@"Extensions\StarterKit\UMBFY.Umbraco.StarterKit\UMBFY.Umbraco.StarterKit.csproj", project, StringComparison.Ordinal);
    }

    [Fact]
    public void ChannelSettings_ConfigureInstallBehavior()
    {
        AssertUpgradeUnattended("appsettings.Umbraco17.json", expected: false);
        AssertInstallMissingDatabase("appsettings.Umbraco17.json", expected: true);
    }

    [Fact]
    public void CompiledChannel_MatchesDefaultHostWhenTestsAreNotRetargeted()
    {
        // The host must compile as 18 by default. When the run itself was retargeted with
        // -p:UmbracoChannel=17, the host is expected to report 17 and asserting 18 would be
        // asserting the opposite of what was asked for, which is what the test's name has
        // always said.
#if UMBRACO_CHANNEL_17
        Assert.Equal("17", UMBFY.Umbraco.Web.CompiledUmbracoChannel.Value);
#else
        Assert.Equal("18", UMBFY.Umbraco.Web.CompiledUmbracoChannel.Value);
#endif
    }

    [Fact]
    public void SqlitePath_CreatesDataDirectoryWhenMissing()
    {
        string temp = Path.Combine(Path.GetTempPath(), "umbfy-sqlite-" + Guid.NewGuid().ToString("N"));
        try
        {
            string dsn = UMBFY.Umbraco.Web.ChannelConnectionStrings.DefaultSqliteConnectionString("17");
            string? path = UMBFY.Umbraco.Web.UmbracoSqlitePath.ResolveFilePath(temp, dsn);
            Assert.Contains(Path.Combine("umbraco", "Data", "Umbraco_v17_001.sqlite.db"), path);
            UMBFY.Umbraco.Web.UmbracoSqlitePath.EnsureParentDirectory(temp, dsn);
            Assert.True(Directory.Exists(Path.Combine(temp, "umbraco", "Data")));
        }
        finally
        {
            if (Directory.Exists(temp))
            {
                Directory.Delete(temp, recursive: true);
            }
        }
    }

    [Fact]
    public void WebProject_IsTheUmbracoValidationHost()
    {
        Assert.Equal("UMBFY.Umbraco.Web", typeof(Program).Assembly.GetName().Name);
    }

    private static void AssertUpgradeUnattended(string fileName, bool expected)
    {
        string path = Path.Combine(FindRepoRoot(), "src", "Platform", "UMBFY.Umbraco.Web", fileName);
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(
            expected,
            document.RootElement.GetProperty("Umbraco").GetProperty("CMS").GetProperty("Unattended").GetProperty("UpgradeUnattended").GetBoolean());
    }

    private static void AssertInstallMissingDatabase(string fileName, bool expected)
    {
        string path = Path.Combine(FindRepoRoot(), "src", "Platform", "UMBFY.Umbraco.Web", fileName);
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        Assert.Equal(
            expected,
            document.RootElement.GetProperty("Umbraco").GetProperty("CMS").GetProperty("Global").GetProperty("InstallMissingDatabase").GetBoolean());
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
