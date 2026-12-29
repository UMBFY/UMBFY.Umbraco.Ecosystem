using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.HostTests;

/// <summary>Boots a fresh, disposable host on the explicitly selected provider.</summary>
public sealed class InqivoMigrationHost : IAsyncLifetime
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"umbfy-inqivo-host-{Guid.NewGuid():N}");
    private readonly string? _sqlServer = GetSqlServerConnection();
    private string? _sqlDatabase;
    private WebApplication? _app;

    public bool UsesSqlServer => _sqlServer is not null;
    public IServiceProvider Services => _app!.Services;
    public T Get<T>() where T : notnull => Services.GetRequiredService<T>();

    private static string? GetSqlServerConnection()
    {
        string provider = Environment.GetEnvironmentVariable("INQIVO_MIGRATION_PROVIDER") ?? "sqlite";
        return provider switch
        {
            "sqlite" => null,
            "sqlserver" => Environment.GetEnvironmentVariable("INQIVO_SQLSERVER_CONNECTION") is { Length: > 0 } connection
                ? new SqlConnectionStringBuilder(connection) { InitialCatalog = "master" }.ConnectionString
                : throw new InvalidOperationException("SQL Server was requested but no test connection was supplied."),
            _ => throw new InvalidOperationException("Unsupported test database provider."),
        };
    }

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.Combine(_root, "wwwroot"));
        Directory.CreateDirectory(Path.Combine(_root, "Views"));
        (string connectionString, string providerName) = await CreateDatabaseAsync();
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = _root,
            EnvironmentName = "Development",
            ApplicationName = typeof(InqivoMigrationHost).Assembly.GetName().Name,
        });
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:umbracoDbDSN"] = connectionString,
            ["ConnectionStrings:umbracoDbDSN_ProviderName"] = providerName,
            ["Umbraco:CMS:Global:InstallMissingDatabase"] = "true",
            ["Umbraco:CMS:Unattended:InstallUnattended"] = "true",
            ["Umbraco:CMS:Unattended:UpgradeUnattended"] = "true",
            ["Umbraco:CMS:Unattended:PackageMigrationsUnattended"] = "true",
            ["Umbraco:CMS:Unattended:UnattendedUserName"] = "Test",
            ["Umbraco:CMS:Unattended:UnattendedUserEmail"] = "test@example.invalid",
            ["Umbraco:CMS:Unattended:UnattendedUserPassword"] = Guid.NewGuid().ToString("N") + "aA1!",
            ["Umbraco:CMS:ModelsBuilder:ModelsMode"] = "Nothing",
            ["Umbraco:CMS:Hosting:Debug"] = "false",
            // Use a disposable local test site.
            ["Umbraco:CMS:WebRouting:UmbracoApplicationUrl"] = "https://localhost/",
        });
        builder.WebHost.UseTestServer();
        builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(2));
        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(_root, "keys")));
        builder.CreateUmbracoBuilder().AddBackOffice().AddWebsite().AddComposers().Build();

        _app = builder.Build();
        await _app.BootUmbracoAsync();
        _app.UseUmbraco()
            .WithMiddleware(u => { u.UseBackOffice(); u.UseWebsite(); })
            .WithEndpoints(u => { u.UseBackOfficeEndpoints(); u.UseWebsiteEndpoints(); });
        await _app.StartAsync();

        // Umbraco 18 runs package migrations in the background, and reports Run before it has rebuilt its caches.
        // Writing during that rebuild deadlocks SQLite, so wait for the service itself, not for the level.
        Task? startup = Services.GetServices<IHostedService>().OfType<BackgroundService>()
            .SingleOrDefault(s => s.GetType().Name == "UnattendedUpgradeBackgroundService")?.ExecuteTask;
        if (startup is not null)
            await startup.WaitAsync(TimeSpan.FromSeconds(120));

        IRuntimeState runtime = Get<IRuntimeState>();
        Assert.True(runtime.Level == RuntimeLevel.Run, $"{runtime.Level}: {runtime.BootFailedException}");
    }

    public async Task DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }

        await DropSqlDatabaseAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder that is still locked is harmless.
        }
    }

    private async Task<(string ConnectionString, string ProviderName)> CreateDatabaseAsync()
    {
        if (_sqlServer is null)
        {
            return ($"Data Source={Path.Combine(_root, "test.sqlite.db")};Cache=Shared;Foreign Keys=True;Pooling=True", "Microsoft.Data.Sqlite");
        }

        string name = $"inqivo_host_{Guid.NewGuid():N}";
        await ExecuteOnSqlServerAsync($"CREATE DATABASE [{name}]");
        _sqlDatabase = name;
        return (new SqlConnectionStringBuilder(_sqlServer) { InitialCatalog = name }.ConnectionString, "Microsoft.Data.SqlClient");
    }

    private async Task DropSqlDatabaseAsync()
    {
        if (_sqlDatabase is null)
            return;

        SqlConnection.ClearAllPools();
        await ExecuteOnSqlServerAsync(
            $"ALTER DATABASE [{_sqlDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_sqlDatabase}]");
    }

    private async Task ExecuteOnSqlServerAsync(string sql)
    {
        await using var connection = new SqlConnection(_sqlServer);
        await connection.OpenAsync();
        await using SqlCommand command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}
