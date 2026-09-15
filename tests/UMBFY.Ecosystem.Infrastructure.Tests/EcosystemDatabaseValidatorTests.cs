using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using UMBFY.Ecosystem.Infrastructure.Options;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

public sealed class EcosystemDatabaseValidatorTests
{
    [Fact]
    public void Production_Rejects_Sqlite()
    {
        var options = new EcosystemDatabaseOptions { Provider = EcosystemDatabaseProvider.Sqlite };
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            EcosystemDatabaseValidator.ValidateOrThrow(
                options,
                "Data Source=umbfy-ecosystem.db",
                new FakeHostEnvironment("Production")));

        Assert.Contains("SqlServer", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("SQLite", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Production_Rejects_Missing_Connection_String()
    {
        var options = new EcosystemDatabaseOptions { Provider = EcosystemDatabaseProvider.SqlServer };
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            EcosystemDatabaseValidator.ValidateOrThrow(
                options,
                null,
                new FakeHostEnvironment("Production")));

        Assert.Contains("ConnectionStrings:Default", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Production_Rejects_Sqlite_File_Fallback()
    {
        var options = new EcosystemDatabaseOptions { Provider = EcosystemDatabaseProvider.SqlServer };
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            EcosystemDatabaseValidator.ValidateOrThrow(
                options,
                "Data Source=umbfy-ecosystem.db",
                new FakeHostEnvironment("Production")));

        Assert.True(
            ex.Message.Contains("Initial Catalog", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("SQLite", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("valid SQL Server", StringComparison.OrdinalIgnoreCase),
            ex.Message);
    }

    [Fact]
    public void Production_Rejects_LocalDb()
    {
        var options = new EcosystemDatabaseOptions { Provider = EcosystemDatabaseProvider.SqlServer };
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            EcosystemDatabaseValidator.ValidateOrThrow(
                options,
                "Server=(localdb)\\mssqllocaldb;Database=umbfy;Encrypt=True;TrustServerCertificate=True",
                new FakeHostEnvironment("Production")));

        Assert.Contains("LocalDB", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Production_Rejects_Encrypt_False()
    {
        var options = new EcosystemDatabaseOptions { Provider = EcosystemDatabaseProvider.SqlServer };
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            EcosystemDatabaseValidator.ValidateOrThrow(
                options,
                "Server=sql.example.com;Database=umbfy;User Id=app;Password=x;Encrypt=False",
                new FakeHostEnvironment("Production")));

        Assert.Contains("Encrypt", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Production_Accepts_SqlServer_With_Encrypt()
    {
        var options = new EcosystemDatabaseOptions { Provider = EcosystemDatabaseProvider.SqlServer };
        EcosystemDatabaseValidator.ValidateOrThrow(
            options,
            "Server=sql.example.com,1433;Database=umbfy_ecosystem;User Id=app;Password=x;Encrypt=True",
            new FakeHostEnvironment("Production"));
    }

    [Fact]
    public void Development_Allows_Sqlite_Fallback_Resolution()
    {
        var options = new EcosystemDatabaseOptions { Provider = EcosystemDatabaseProvider.Sqlite };
        string resolved = EcosystemDatabaseValidator.ResolveConnectionString(
            options,
            null,
            new FakeHostEnvironment("Development"));

        Assert.Equal("Data Source=umbfy-ecosystem.db", resolved);
    }

    [Fact]
    public void Development_Rejects_SqlServer_Without_Connection()
    {
        var options = new EcosystemDatabaseOptions { Provider = EcosystemDatabaseProvider.SqlServer };
        Assert.Throws<InvalidOperationException>(() =>
            EcosystemDatabaseValidator.ResolveConnectionString(
                options,
                null,
                new FakeHostEnvironment("Development")));
    }

    private sealed class FakeHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
