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
    internal const string PeerRootVariable = "INQIVO_TEST_MULTINODE_ROOT";
    internal const string PeerDatabaseVariable = "INQIVO_TEST_MULTINODE_DB";
    internal const string PeerPipeVariable = "INQIVO_TEST_MULTINODE_PIPE";
    private readonly string? _peerRoot = GetPeerRoot();
    private string? _sqlDatabase;
    private WebApplication? _app;

    internal string Root => _root;
    internal string? SqlDatabase => _sqlDatabase;
    internal bool IsPeer => _peerRoot is not null;
    internal string PeerPipeName => Environment.GetEnvironmentVariable(PeerPipeVariable)
        ?? throw new InvalidOperationException("Missing multi-node test pipe.");

    private static bool IsGeneratedName(string? value, string prefix) =>
        value is not null && value.StartsWith(prefix, StringComparison.Ordinal)
        && Guid.TryParseExact(value[prefix.Length..], "N", out _);

    private static string? GetPeerRoot()
    {
        string? root = Environment.GetEnvironmentVariable(PeerRootVariable);
        string? pipe = Environment.GetEnvironmentVariable(PeerPipeVariable);
        string? database = Environment.GetEnvironmentVariable(PeerDatabaseVariable);
        if (root is null && pipe is null && database is null)
            return null;

        // Only a disposable fixture directory and database are accepted. The peer never owns either.
        if (root is null || !IsGeneratedName(pipe, "umbfy-inqivo-")
            || !IsGeneratedName(Path.GetFileName(root), "umbfy-inqivo-host-")
            || !string.Equals(root, Path.Combine(Path.GetFullPath(Path.GetTempPath()), Path.GetFileName(root)), StringComparison.Ordinal)
            || !Directory.Exists(Path.Combine(root, "keys"))
            || (database is not null && !IsGeneratedName(database, "inqivo_host_")))
            throw new InvalidOperationException("Invalid multi-node fixture coordinates.");
        return root;
    }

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
            ["Umbraco:CMS:Global:InstallMissingDatabase"] = IsPeer ? "false" : "true",
            ["Umbraco:CMS:Unattended:InstallUnattended"] = IsPeer ? "false" : "true",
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
        builder.CreateUmbracoBuilder().AddBackOffice().AddWebsite().AddComposers().Build();
        string sharedRoot = _peerRoot ?? _root;
        DirectoryInfo keys = Directory.CreateDirectory(Path.Combine(sharedRoot, "keys"));
        builder.Services.AddDataProtection().SetApplicationName(Path.GetFileName(sharedRoot))
            .PersistKeysToFileSystem(keys);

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
        string? peerDatabase = Environment.GetEnvironmentVariable(PeerDatabaseVariable);
        if (_sqlServer is null)
        {
            string path = Path.Combine(_peerRoot ?? _root, "test.sqlite.db");
            if (IsPeer && (peerDatabase is not null || !File.Exists(path)))
                throw new InvalidOperationException("The multi-node SQLite fixture does not exist.");
            return ($"Data Source={path};Cache=Shared;Foreign Keys=True;Pooling=True", "Microsoft.Data.Sqlite");
        }

        if (IsPeer)
        {
            if (peerDatabase is null || !IsGeneratedName(peerDatabase, "inqivo_host_"))
                throw new InvalidOperationException("The multi-node SQL Server fixture is missing.");
            return (new SqlConnectionStringBuilder(_sqlServer) { InitialCatalog = peerDatabase }.ConnectionString, "Microsoft.Data.SqlClient");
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
