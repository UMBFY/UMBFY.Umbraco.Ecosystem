using System.Reflection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Infrastructure.Search;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.HostTests;

/// <summary>Umbraco keeps static state, so all tests share one site and run one after another.</summary>
[CollectionDefinition(Name)]
public sealed class CollaborationHostCollection : ICollectionFixture<CollaborationHost>
{
    public const string Name = "Collaboration host";
}

/// <summary>
/// A running Umbraco site with Collaboration. It uses SQLite, or a new database on SQL Server when
/// <see cref="SqlServerVariable"/> is set.
/// </summary>
public sealed class CollaborationHost : IAsyncLifetime
{
    /// <summary>A connection to SQL Server that may create databases.</summary>
    private const string SqlServerVariable = "COLLABORATION_SQLSERVER_CONNECTION";

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"umbfy-collab-host-{Guid.NewGuid():N}");
    private readonly string? _sqlServer = Environment.GetEnvironmentVariable(SqlServerVariable) is { Length: > 0 } value ? value : null;
    private string? _sqlDatabase;
    private WebApplication? _app;

    /// <summary>True when the site runs on SQL Server.</summary>
    public bool UsesSqlServer => _sqlServer is not null;

    public IServiceProvider Services => _app!.Services;
    public IContentType PageType { get; private set; } = null!;

    public T Get<T>() where T : notnull => Services.GetRequiredService<T>();

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.Combine(_root, "wwwroot"));
        Directory.CreateDirectory(Path.Combine(_root, "Views"));
        (string connectionString, string providerName) = await CreateDatabaseAsync();
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = _root,
            EnvironmentName = "Development",
            ApplicationName = typeof(CollaborationHost).Assembly.GetName().Name,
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
            ["Umbraco:CMS:WebRouting:UmbracoApplicationUrl"] = "https://localhost/",
            // The tests call the reminder store themselves.
            ["UMBFY:Collaboration:TaskReminders:Enabled"] = "false",
            ["UMBFY:Collaboration:NotificationRetention:Enabled"] = "false",
        });
        builder.WebHost.UseTestServer();
        builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(2));
        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(_root, "keys")));
        builder.CreateUmbracoBuilder().AddBackOffice().AddWebsite().AddComposers().Build();

        // Search indexing is not under test, and on SQLite it competes with the writes of the tests.
        builder.Services.AddUnique(DispatchProxy.Create<IUmbracoIndexingHandler, NoIndexing>());
        ServiceDescriptor[] rebuilds =
            [.. builder.Services.Where(s => !s.IsKeyedService && s.ImplementationType?.Name.StartsWith("RebuildOnStart", StringComparison.Ordinal) == true)];
        Assert.NotEmpty(rebuilds);
        foreach (ServiceDescriptor rebuild in rebuilds)
            builder.Services.Remove(rebuild);

        _app = builder.Build();
        await _app.BootUmbracoAsync();
        _app.UseUmbraco()
            .WithMiddleware(u => { u.UseBackOffice(); u.UseWebsite(); })
            .WithEndpoints(u => { u.UseBackOfficeEndpoints(); u.UseWebsiteEndpoints(); });
        await _app.StartAsync();

        // Umbraco 18 runs package migrations in the background, and reports Run before it has rebuilt its caches.
        Task? startup = Services.GetServices<IHostedService>().OfType<BackgroundService>()
            .SingleOrDefault(s => s.GetType().Name == "UnattendedUpgradeBackgroundService")?.ExecuteTask;
        if (startup is not null)
            await startup.WaitAsync(TimeSpan.FromSeconds(60));

        IRuntimeState runtime = Get<IRuntimeState>();
        Assert.True(runtime.Level == RuntimeLevel.Run, $"{runtime.Level}: {runtime.BootFailedException}");

        PageType = new ContentType(Get<IShortStringHelper>(), Constants.System.Root)
        {
            Key = Guid.NewGuid(), Alias = "page", Name = "Page", AllowedAsRoot = true,
        };
        Assert.True((await Get<IContentTypeService>().CreateAsync(PageType, Constants.Security.SuperUserKey)).Success);
        PageType.AllowedContentTypes = [new ContentTypeSort(PageType.Key, 0, PageType.Alias)];
        Assert.True((await Get<IContentTypeService>().UpdateAsync(PageType, Constants.Security.SuperUserKey)).Success);
    }

    public async Task DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.StopAsync();
            await _app.DisposeAsync();
        }

        if (_sqlDatabase is not null)
        {
            SqlConnection.ClearAllPools();
            await ExecuteOnSqlServerAsync(
                $"ALTER DATABASE [{_sqlDatabase}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_sqlDatabase}]");
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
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
            return ($"Data Source={Path.Combine(_root, "test.sqlite.db")};Cache=Shared;Foreign Keys=True;Pooling=True", "Microsoft.Data.Sqlite");

        string name = $"collab_host_{Guid.NewGuid():N}";
        await ExecuteOnSqlServerAsync($"CREATE DATABASE [{name}]");
        _sqlDatabase = name;
        return (new SqlConnectionStringBuilder(_sqlServer) { InitialCatalog = name }.ConnectionString, "Microsoft.Data.SqlClient");
    }

    private async Task ExecuteOnSqlServerAsync(string sql)
    {
        await using var connection = new SqlConnection(_sqlServer);
        await connection.OpenAsync();
        await using SqlCommand command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Answers that indexing is off.</summary>
    public class NoIndexing : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.ReturnType == typeof(bool) ? false : null;
    }
}
