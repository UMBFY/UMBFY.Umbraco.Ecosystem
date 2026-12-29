using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using File = System.IO.File;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using UMBFY.Umbraco.Collaboration;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Infrastructure.Search;
#if COLLABORATION_V2
using StackExchange.Redis;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Infrastructure;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Teamwork;
using UMBFY.Umbraco.Collaboration.Teamwork.Persistence;
using Umbraco.Cms.Infrastructure.Scoping;
#endif

// Only the disposable CI service is accepted, never a configured site database.
if (args.Length != 5 || args[0] is not ("previous" or "node-a" or "node-b" or "cleanup"))
    throw new ArgumentException("Expected mode, node directory, shared directory, database name and Redis proxy port.");
string mode = args[0], root = Path.GetFullPath(args[1]), shared = Path.GetFullPath(args[2]), database = args[3];
Require(Regex.IsMatch(database, @"\Acollab_farm_[0-9a-f]{32}\z"), "Invalid disposable database name.");
Require(int.TryParse(args[4], out int redisPort) && redisPort is > 0 and <= 65535, "Invalid proxy port.");
string connection = Environment.GetEnvironmentVariable("COLLABORATION_FARM_SQLSERVER_CONNECTION")
    ?? throw new InvalidOperationException("Missing disposable SQL Server connection.");
SqlConnectionStringBuilder sql = new(connection);
Require(sql.DataSource is "127.0.0.1,1433" or "localhost,1433", "Use a dedicated loopback SQL Server.");
Require(string.IsNullOrEmpty(sql.InitialCatalog) || sql.InitialCatalog == "master", "Use the master connection, not an existing site.");
if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
{
    if (!string.IsNullOrEmpty(sql.Password)) Console.WriteLine("::add-mask::" + sql.Password);
    Console.WriteLine("::add-mask::" + connection);
}
sql.InitialCatalog = "master";
if (mode == "cleanup")
{
    await ExecuteSql(sql.ConnectionString, $"IF DB_ID(N'{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END");
#if COLLABORATION_V2
    await using ConnectionMultiplexer redis = await ConnectionMultiplexer.ConnectAsync("127.0.0.1:6379,abortConnect=false");
    var db = redis.GetDatabase();
    await db.PingAsync();
    await foreach (RedisKey key in redis.GetServer(redis.GetEndPoints().Single()).KeysAsync(pattern: database + ":*"))
        await db.KeyDeleteAsync(key);
#endif
    Console.WriteLine("DISPOSABLE FARM DATABASE AND REDIS PREFIX CLEANUP: PASS");
    return;
}
#if COLLABORATION_V2
Require(mode is "node-a" or "node-b", "Candidate can only run farm nodes.");
#else
Require(mode == "previous", "Published package can only seed the previous site.");
#endif
if (mode == "previous") await ExecuteSql(sql.ConnectionString, $"CREATE DATABASE [{database}]");
sql.InitialCatalog = database;
string statePath = Path.Combine(shared, "state.json");
Directory.CreateDirectory(Path.Combine(root, "wwwroot"));
Directory.CreateDirectory(Path.Combine(root, "Views"));
WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = [],
    ContentRootPath = root,
    EnvironmentName = "Development",
    ApplicationName = Assembly.GetExecutingAssembly().GetName().Name,
});
builder.Configuration.Sources.Clear();
string generated = Guid.NewGuid().ToString("N") + "aA1!";
if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
    Console.WriteLine("::add-mask::" + generated);
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["ConnectionStrings:umbracoDbDSN"] = sql.ConnectionString,
    ["ConnectionStrings:umbracoDbDSN_ProviderName"] = "Microsoft.Data.SqlClient",
    ["Umbraco:CMS:Global:InstallMissingDatabase"] = "true",
    ["Umbraco:CMS:Unattended:InstallUnattended"] = "true",
    ["Umbraco:CMS:Unattended:UpgradeUnattended"] = "true",
    ["Umbraco:CMS:Unattended:PackageMigrationsUnattended"] = "true",
    ["Umbraco:CMS:Unattended:UnattendedUserName"] = "Packaged validation",
    ["Umbraco:CMS:Unattended:UnattendedUserEmail"] = "validation@example.invalid",
    ["Umbraco:CMS:Unattended:UnattendedUserPassword"] = generated,
    ["Umbraco:CMS:ModelsBuilder:ModelsMode"] = "Nothing",
    ["Umbraco:CMS:Hosting:Debug"] = "false",
    ["Umbraco:CMS:WebRouting:UmbracoApplicationUrl"] = $"https://{mode}.test/",
    ["UMBFY:Collaboration:Distributed:Enabled"] = (mode != "previous").ToString(),
    ["UMBFY:Collaboration:Distributed:ConnectionString"] = $"127.0.0.1:{redisPort},abortConnect=false",
    ["UMBFY:Collaboration:Distributed:KeyPrefix"] = database + ":",
    ["UMBFY:Collaboration:TaskReminders:Enabled"] = "false",
    ["UMBFY:Collaboration:NotificationRetention:Enabled"] = "false",
});
builder.WebHost.UseTestServer();
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(5));
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(shared, "keys")));
builder.CreateUmbracoBuilder().AddBackOffice().AddWebsite().AddComposers().Build();
// Search indexing is out of scope; keep the same isolation as the existing packaged host gate.
builder.Services.AddUnique(DispatchProxy.Create<IUmbracoIndexingHandler, NoIndexing>());
foreach (ServiceDescriptor descriptor in builder.Services.Where(s => !s.IsKeyedService &&
    s.ImplementationType?.Name.StartsWith("RebuildOnStart", StringComparison.Ordinal) == true).ToArray())
    builder.Services.Remove(descriptor);

await using WebApplication app = builder.Build();
await app.BootUmbracoAsync();
app.UseUmbraco().WithMiddleware(u => { u.UseBackOffice(); u.UseWebsite(); })
    .WithEndpoints(u => { u.UseBackOfficeEndpoints(); u.UseWebsiteEndpoints(); });
await app.StartAsync();
try
{
    Task? startup = app.Services.GetServices<IHostedService>().OfType<BackgroundService>()
        .SingleOrDefault(s => s.GetType().Name == "UnattendedUpgradeBackgroundService")?.ExecuteTask;
    if (startup is not null) await startup.WaitAsync(TimeSpan.FromSeconds(90));
    IRuntimeState runtime = app.Services.GetRequiredService<IRuntimeState>();
    Require(runtime.Level == RuntimeLevel.Run, $"Host did not reach Run: {runtime.Level}.");
    ICollaborationModule module = app.Services.GetRequiredService<ICollaborationModule>();
    Require(module.PackageId == "UMBFY.Umbraco.Collaboration", "Package composer did not register.");

    IContentService content = app.Services.GetRequiredService<IContentService>();
    if (mode == "previous")
    {
        ContentType type = new(app.Services.GetRequiredService<IShortStringHelper>(), Constants.System.Root)
        {
            Key = Guid.NewGuid(), Alias = "packagedFarmPage", Name = "Packaged farm page", AllowedAsRoot = true,
        };
        Require((await app.Services.GetRequiredService<IContentTypeService>().CreateAsync(type, Constants.Security.SuperUserKey)).Success,
            "Previous document type creation failed.");
        IContent page = content.Create("Previous native page", Constants.System.Root, type.Alias);
        Require(content.Save(page).Success && content.Publish(page, ["*"], Constants.Security.SuperUserId).Success, "Previous native save/publish failed.");
        await AssertSqlPage(sql.ConnectionString, page.Key);
        await WriteJson(statePath, new FarmState(page.Key, Guid.NewGuid(), Guid.NewGuid(), null));
        return;
    }
#if COLLABORATION_V2
    FarmState state = ReadState(statePath);
    IContent original = content.GetById(state.ResourceKey) ?? throw new InvalidOperationException("Previous page missing after upgrade.");
    Require(original.Name == "Previous native page" && original.Published, "Previous page did not survive upgrade.");
    await AssertSqlPage(sql.ConnectionString, state.ResourceKey);
    using (IScope scope = app.Services.GetRequiredService<IScopeProvider>().CreateScope(autoComplete: true))
    {
        string[] tables = [.. scope.SqlContext.SqlSyntax.GetTablesInSchema(scope.Database)];
        foreach (string table in new[] { "umbfyCollaborationThreads", "umbfyCollaborationComments",
            "umbfyCollaborationNotifications", "umbfyCollaborationNotificationPreferences",
            "umbfyCollaborationNotificationReceipts", EditReservationDto.Table, ActivityHistoryRow.Table })
            Require(tables.Contains(table, StringComparer.OrdinalIgnoreCase), "Missing migrated table: " + table);
    }

    IDiscussionStore discussions = app.Services.GetRequiredService<IDiscussionStore>();
    IDiscussionInboxStore inbox = app.Services.GetRequiredService<IDiscussionInboxStore>();
    ICollaborationDistributedStatus status = app.Services.GetRequiredService<ICollaborationDistributedStatus>();
    IPresenceStore presence = app.Services.GetRequiredService<IPresenceStore>();
    Require(status.IsDistributedEnabled && presence is RedisPresenceStore, "Distributed store not registered.");
    await Until(() => status.IsStoreReachable, "Redis unavailable at node startup");
    DiscussionResource resource = new("content", state.ResourceKey);
    DiscussionActor author = new(state.Actor, "Farm editor");

    if (mode == "node-a" && state.Thread is null)
    {
        DiscussionThread thread = discussions.CreateThread(resource, author, "Farm durable discussion", [new(state.Recipient, "mention")]);
        state = state with { Thread = thread.ThreadKey };
        await WriteJson(statePath, state);
    }
    Guid threadKey = state.Thread ?? throw new InvalidOperationException("Node A did not create discussion.");
    Require(discussions.FindThread(resource, threadKey)?.Body == "Farm durable discussion", "Shared discussion missing.");
    Require(inbox.List(state.Recipient, long.MaxValue, false, 25).Any(n => n.ThreadKey == threadKey), "Shared inbox missing.");
    await WriteJson(Path.Combine(root, "ready"), Environment.ProcessId);

    // Fixed, bounded test-only commands from the parent process; no network mutation endpoint.
    string other = mode == "node-a" ? "node-b" : "node-a";
    foreach (string command in new[] { "presence", "observe", "outage", "recover", "observe-recovered", "verify", "stop" })
    {
        string request = Path.Combine(root, command + ".request");
        await Until(() => File.Exists(request), "Timed out waiting for " + command, 180);
        switch (command)
        {
            case "presence":
            case "recover":
                await Until(() => status.IsStoreReachable, "Redis did not connect/recover");
                DateTimeOffset now = DateTimeOffset.UtcNow;
                string id = database + ":" + mode + ":" + command;
                await presence.UpsertSessionAsync(new PresenceSession(id, new CollaborationUser(state.Actor.ToString("D"), "Farm editor"),
                    id, now, now, now, isActive: true));
                break;
            case "observe":
            case "observe-recovered":
                string stage = command == "observe" ? "presence" : "recover";
                Require(await presence.FindByConnectionIdAsync(database + ":" + other + ":" + stage) is not null,
                    "Other process's Redis session missing.");
                break;
            case "outage":
                await Until(() => !status.IsStoreReachable, "Redis outage was not observed");
                Require((await presence.GetAllSessionsAsync()).Count == 0, "Presence did not degrade during outage.");
                IContent page = content.Create("Outage page " + mode, Constants.System.Root, "packagedFarmPage");
                Require(content.Save(page).Success && content.Publish(page, ["*"], Constants.Security.SuperUserId).Success, "Native save/publish failed during outage.");
                await AssertSqlPage(sql.ConnectionString, page.Key);
                await WriteJson(Path.Combine(shared, mode + "-outage.json"), page.Key);
                Require(discussions.AddReply(resource, threadKey, author, "Reply from " + mode) is not null,
                    "Durable discussion write failed during outage.");
                break;
            case "verify":
                Guid otherPage = JsonSerializer.Deserialize<Guid>(await File.ReadAllTextAsync(Path.Combine(shared, other + "-outage.json")));
                IContent observed = content.GetById(otherPage) ?? throw new InvalidOperationException("Other node's native page missing.");
                Require(observed.Published && observed.Name == "Outage page " + other, "Other node's publish not persisted.");
                await AssertSqlPage(sql.ConnectionString, otherPage);
                Require(discussions.ListReplies(resource, threadKey, 0, 25)?.Items.Any(r => r.Body == "Reply from " + other) == true,
                    "Other node's durable reply missing.");
                break;
        }
        await File.WriteAllTextAsync(Path.Combine(root, command + ".done"), "pass");
    }
#endif
}
finally { await app.StopAsync(); }

static async Task ExecuteSql(string connectionString, string statement)
{
    await using SqlConnection connection = new(connectionString);
    await connection.OpenAsync();
    await using SqlCommand command = connection.CreateCommand();
    command.CommandText = statement;
    await command.ExecuteNonQueryAsync();
}

static async Task AssertSqlPage(string connectionString, Guid key)
{
    await using SqlConnection connection = new(connectionString);
    await connection.OpenAsync();
    await using SqlCommand command = connection.CreateCommand();
    command.CommandText = "SELECT COUNT(*) FROM umbracoNode WHERE uniqueId = @key";
    command.Parameters.AddWithValue("@key", key);
    Require(Convert.ToInt32(await command.ExecuteScalarAsync()) == 1, "Native page not in designated SQL database.");
}

static async Task WriteJson<T>(string path, T value)
{
    string temp = path + ".tmp";
    await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(value));
    File.Move(temp, path, overwrite: true);
}

#if COLLABORATION_V2
static FarmState ReadState(string path) => JsonSerializer.Deserialize<FarmState>(File.ReadAllText(path))
    ?? throw new InvalidOperationException("Missing farm state.");

static async Task Until(Func<bool> condition, string error, int seconds = 90)
{
    DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(seconds);
    while (!condition())
    {
        Require(DateTimeOffset.UtcNow < deadline, error);
        await Task.Delay(200);
    }
}
#endif

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed record FarmState(Guid ResourceKey, Guid Actor, Guid Recipient, Guid? Thread);

public class NoIndexing : DispatchProxy
{
    protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.ReturnType == typeof(bool) ? false : null;
}
