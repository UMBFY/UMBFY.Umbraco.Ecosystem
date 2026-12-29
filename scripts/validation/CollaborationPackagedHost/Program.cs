using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using UMBFY.Umbraco.Collaboration;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Infrastructure.Search;
using File = System.IO.File;
#if COLLABORATION_V2
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Teamwork;
using UMBFY.Umbraco.Collaboration.Teamwork.Persistence;
using Umbraco.Cms.Infrastructure.Scoping;
#endif

// Each phase runs in a separate process: no reused Umbraco static state, service provider or database cache.
if (args.Length != 4 || args[0] is not ("previous" or "fresh" or "upgrade" or "restart" or "cleanup")
    || args[2] is not ("SQLite" or "SqlServer"))
    throw new ArgumentException("Expected phase, disposable site directory, database provider and disposable database name.");
string phase = args[0], root = Path.GetFullPath(args[1]), provider = args[2], database = args[3];
bool sqlServer = provider == "SqlServer";
SqlConnectionStringBuilder? sql = null;
if (sqlServer)
{
    Require(Regex.IsMatch(database, @"\Acollab_pkg_[0-9a-f]{32}\z"), "Invalid disposable database name.");
    string connection = Environment.GetEnvironmentVariable("COLLABORATION_PACKAGED_SQLSERVER_CONNECTION")
        ?? throw new InvalidOperationException("SQL Server gate requires a disposable local SQL Server connection.");
    sql = new SqlConnectionStringBuilder(connection);
    Require(sql.DataSource is "127.0.0.1,1433" or "localhost,1433",
        "Packaged validation is restricted to a disposable loopback SQL Server on port 1433.");
    Require(string.IsNullOrEmpty(sql.InitialCatalog) || sql.InitialCatalog == "master", "Use the master connection, not an existing site database.");
    if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
    {
        if (!string.IsNullOrEmpty(sql.Password)) Console.WriteLine("::add-mask::" + sql.Password);
        Console.WriteLine("::add-mask::" + connection);
    }
    sql.InitialCatalog = "master";
    if (phase == "cleanup")
    {
        await ExecuteSqlAsync(sql.ConnectionString,
            $"IF DB_ID(N'{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END");
        Console.WriteLine("DISPOSABLE SQL SERVER DATABASE CLEANUP: PASS");
        return;
    }
}
else
{
    Require(phase != "cleanup" && database == "-", "Unexpected SQLite database argument.");
}
string statePath = Path.Combine(root, "validation-state.json");
bool initial = phase is "previous" or "fresh";
Require(initial != File.Exists(statePath), "Unexpected disposable site state.");
#if COLLABORATION_V2
Require(phase != "previous", "Previous phase must use the previous NuGet package.");
#else
Require(phase == "previous", "Only the previous phase may use the previous NuGet package.");
#endif

if (sql is not null)
{
    if (initial) await ExecuteSqlAsync(sql.ConnectionString, $"CREATE DATABASE [{database}]");
    sql.InitialCatalog = database;
}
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
    ["ConnectionStrings:umbracoDbDSN"] = sql?.ConnectionString ?? $"Data Source={Path.Combine(root, "site.sqlite.db")};Cache=Shared;Foreign Keys=True;Pooling=True",
    ["ConnectionStrings:umbracoDbDSN_ProviderName"] = sqlServer ? "Microsoft.Data.SqlClient" : "Microsoft.Data.Sqlite",
    ["Umbraco:CMS:Global:InstallMissingDatabase"] = "true",
    ["Umbraco:CMS:Unattended:InstallUnattended"] = "true",
    ["Umbraco:CMS:Unattended:UpgradeUnattended"] = "true",
    ["Umbraco:CMS:Unattended:PackageMigrationsUnattended"] = "true",
    ["Umbraco:CMS:Unattended:UnattendedUserName"] = "Packaged validation",
    ["Umbraco:CMS:Unattended:UnattendedUserEmail"] = "validation@example.invalid",
    ["Umbraco:CMS:Unattended:UnattendedUserPassword"] = generated,
    ["Umbraco:CMS:ModelsBuilder:ModelsMode"] = "Nothing",
    ["Umbraco:CMS:Hosting:Debug"] = "false",
    ["Umbraco:CMS:WebRouting:UmbracoApplicationUrl"] = "https://localhost/",
    ["UMBFY:Collaboration:TaskReminders:Enabled"] = "false",
    ["UMBFY:Collaboration:NotificationRetention:Enabled"] = "false",
});
builder.WebHost.UseTestServer();
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(5));
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(root, "keys")));
builder.CreateUmbracoBuilder().AddBackOffice().AddWebsite().AddComposers().Build();
// Match the source host tests: Examine indexing is out of scope and competes with SQLite writes.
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
    State state;
    if (initial)
    {
        ContentType type = new(app.Services.GetRequiredService<IShortStringHelper>(), Constants.System.Root)
        {
            Key = Guid.NewGuid(), Alias = "packagedValidation", Name = "Packaged validation", AllowedAsRoot = true,
        };
        Require((await app.Services.GetRequiredService<IContentTypeService>().CreateAsync(type, Constants.Security.SuperUserKey)).Success,
            "Native document type creation failed.");
        IContent page = content.Create("Packaged validation page", Constants.System.Root, type.Alias);
        Require(content.Save(page).Success, "Native page save failed.");
        state = new State(page.Key);
    }
    else
    {
        state = JsonSerializer.Deserialize<State>(await File.ReadAllTextAsync(statePath))
            ?? throw new InvalidOperationException("Missing validation state.");
    }
    IContent existing = content.GetById(state.ResourceKey)
        ?? throw new InvalidOperationException("Native content did not survive restart/upgrade.");
    Require(existing.Name == "Packaged validation page", "Native content changed during upgrade.");

#if COLLABORATION_V2
    using (IScope scope = app.Services.GetRequiredService<IScopeProvider>().CreateScope(autoComplete: true))
    {
        string[] actual = [.. scope.SqlContext.SqlSyntax.GetTablesInSchema(scope.Database)];
        foreach (string table in new[] { "umbfyCollaborationThreads", "umbfyCollaborationComments",
            "umbfyCollaborationNotifications", "umbfyCollaborationNotificationPreferences",
            "umbfyCollaborationNotificationReceipts", EditReservationDto.Table, ActivityHistoryRow.Table })
            Require(actual.Contains(table, StringComparer.OrdinalIgnoreCase), "Missing package migration table: " + table);
    }

    ActivityHistorySettings settings = app.Services.GetRequiredService<ActivityHistorySettings>();
    IDiscussionStore discussions = app.Services.GetRequiredService<IDiscussionStore>();
    IDiscussionInboxStore inbox = app.Services.GetRequiredService<IDiscussionInboxStore>();
    ActivityHistoryStore activity = app.Services.GetRequiredService<ActivityHistoryStore>();
    DiscussionResource resource = new("content", state.ResourceKey);
    if (phase is "fresh" or "upgrade")
    {
        Require(!settings.Get().Enabled && settings.Get().RetentionDays == 90, "Activity is not opt-in by default.");
        Guid actor = Guid.NewGuid(), recipient = Guid.NewGuid();
        DiscussionActor author = new(actor, "Editor");
        DiscussionThread thread = discussions.CreateThread(resource, author, "Persisted packaged discussion", [new(recipient, "mention")]);
        DiscussionReply reply = discussions.AddReply(resource, thread.ThreadKey, author, "Persisted packaged reply")
            ?? throw new InvalidOperationException("Reply failed.");
        settings.Save(new ActivityHistoryOptions { Enabled = false, RetentionDays = 180 });
        // Seed the storage directly for the restart test; this does not imply that the disabled recorder emits activity.
        activity.Append(new ActivityHistoryRow
        {
            ActorKey = actor, ResourceKey = resource.Key, ResourceType = resource.Kind, ThreadKey = thread.ThreadKey,
            EventType = "discussion-created", CreatedUtc = DateTime.UtcNow,
        });
        state = state with { ThreadKey = thread.ThreadKey, ReplyKey = reply.ReplyKey, ActorKey = actor, RecipientKey = recipient };
        Require(content.Save(existing).Success, "Native save failed with V2 installed.");
    }
    Guid threadKey = state.ThreadKey ?? throw new InvalidOperationException("Missing durable discussion key.");
    Guid actorKey = state.ActorKey ?? throw new InvalidOperationException("Missing durable actor key.");
    Guid recipientKey = state.RecipientKey ?? throw new InvalidOperationException("Missing durable recipient key.");
    Require(discussions.FindThread(resource, threadKey)?.Body == "Persisted packaged discussion", "Discussion did not survive.");
    Require(discussions.ListReplies(resource, threadKey, 0, 25)?.Items.Any(r =>
        r.ReplyKey == state.ReplyKey && r.Body == "Persisted packaged reply") == true, "Reply did not survive.");
    Require(inbox.List(recipientKey, long.MaxValue, false, 25).Any(n => n.ThreadKey == threadKey), "Inbox did not survive.");
    Require(!settings.Get().Enabled && settings.Get().RetentionDays == 180, "Site activity policy did not survive.");
    Require(activity.List(long.MaxValue, DateTime.UtcNow.AddDays(-1), null, null, null, actorKey)
        .Single().ThreadKey == threadKey, "Activity metadata did not survive.");
#endif
    // Verify the native document is actually in the designated SQL Server database, not a SQLite fallback.
    if (sql is not null)
    {
        await using var connection = new SqlConnection(sql.ConnectionString);
        await connection.OpenAsync();
        await using SqlCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM umbracoNode WHERE uniqueId = @key";
        command.Parameters.AddWithValue("@key", state.ResourceKey);
        Require(Convert.ToInt32(await command.ExecuteScalarAsync()) == 1, "Native content was not stored in the disposable SQL Server database.");
    }
    await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state));
    Console.WriteLine("PACKAGED HOST " + phase + ": PASS");
}
finally { await app.StopAsync(); }

static async Task ExecuteSqlAsync(string connectionString, string statement)
{
    await using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync();
    await using SqlCommand command = connection.CreateCommand();
    command.CommandText = statement;
    await command.ExecuteNonQueryAsync();
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed record State(Guid ResourceKey, Guid? ThreadKey = null, Guid? ReplyKey = null, Guid? ActorKey = null, Guid? RecipientKey = null);

public class NoIndexing : DispatchProxy
{
    protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.ReturnType == typeof(bool) ? false : null;
}
