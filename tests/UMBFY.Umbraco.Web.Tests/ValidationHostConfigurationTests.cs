using System.Text.Json;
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
    public void DevelopmentSettings_UseLocalSqliteWithoutSecrets()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "Platform", "UMBFY.Umbraco.Web", "appsettings.Development.json")));
        JsonElement connectionStrings = document.RootElement.GetProperty("ConnectionStrings");
        string? connectionString = connectionStrings.GetProperty("umbracoDbDSN").GetString();
        Assert.Contains("|DataDirectory|/", connectionString, StringComparison.Ordinal);
        Assert.Contains(".sqlite.db", connectionString, StringComparison.Ordinal);
        Assert.Equal("Microsoft.Data.Sqlite", connectionStrings.GetProperty("umbracoDbDSN_ProviderName").GetString());
        Assert.DoesNotContain("Password=", connectionString, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("User ID=", connectionString, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ChannelSettings_UseSeparateSqliteFilesWithoutSecrets()
    {
        AssertChannelSqlite("appsettings.Umbraco17.json", "Umbraco_v17.sqlite.db");
        AssertChannelSqlite("appsettings.Umbraco18.json", "Umbraco_v18.sqlite.db");
    }

    [Fact]
    public void WebProject_IsTheUmbracoValidationHost()
    {
        Assert.Equal("UMBFY.Umbraco.Web", typeof(Program).Assembly.GetName().Name);
    }

    private static void AssertChannelSqlite(string fileName, string databaseFile)
    {
        string path = Path.Combine(FindRepoRoot(), "src", "Platform", "UMBFY.Umbraco.Web", fileName);
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement connectionStrings = document.RootElement.GetProperty("ConnectionStrings");
        string? connectionString = connectionStrings.GetProperty("umbracoDbDSN").GetString();
        Assert.Contains("|DataDirectory|/", connectionString, StringComparison.Ordinal);
        Assert.Contains(databaseFile, connectionString, StringComparison.Ordinal);
        Assert.Equal("Microsoft.Data.Sqlite", connectionStrings.GetProperty("umbracoDbDSN_ProviderName").GetString());
        Assert.DoesNotContain("Password=", connectionString, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("User ID=", connectionString, StringComparison.OrdinalIgnoreCase);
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
