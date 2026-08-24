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
        string? connectionString = document.RootElement.GetProperty("ConnectionStrings").GetProperty("umbracoDbDSN").GetString();
        Assert.Contains("Umbraco.sqlite.db", connectionString, StringComparison.Ordinal);
        Assert.DoesNotContain("Password=", connectionString, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("User ID=", connectionString, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WebProject_IsTheUmbracoValidationHost()
    {
        Assert.Equal("UMBFY.Umbraco.Web", typeof(Program).Assembly.GetName().Name);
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
