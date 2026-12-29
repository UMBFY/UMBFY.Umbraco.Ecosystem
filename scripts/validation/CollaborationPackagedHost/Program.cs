using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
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
using UMBFY.Umbraco.Collaboration.Teamwork;
using UMBFY.Umbraco.Collaboration.Teamwork.Persistence;
using Umbraco.Cms.Infrastructure.Scoping;
#endif

// Each phase runs in a separate process: no reused Umbraco static state, service provider or database cache.
if (args.Length is not (2 or 3) || args[0] is not ("previous" or "fresh" or "upgrade" or "restart" or "cleanup"))
    throw new ArgumentException("Expected phase and disposable site directory.");
string phase = args[0], root = Path.GetFullPath(args[1]);
string statePath = Path.Combine(root, "validation-state.json");
bool initial = phase is "previous" or "fresh";
string provider = "Microsoft.Data.Sqlite";
string connectionString = $"Data Source={Path.Combine(root, "site.sqlite.db")};Cache=Shared;Foreign Keys=True;Pooling=True";
if (args.Length == 3)
{
    string database = args[2];
    Require(Regex.IsMatch(database, @"\Acollab_upgrade_[0-9a-f]{32}\z"), "Invalid disposable upgrade database name.");
    string connection = Environment.GetEnvironmentVariable("COLLABORATION_UPGRADE_SQLSERVER_CONNECTION")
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
    if (phase == "cleanup")
    {
        await ExecuteSql(sql.ConnectionString, $"IF DB_ID(N'{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END");
        return;
    }
    if (initial) await ExecuteSql(sql.ConnectionString, $"CREATE DATABASE [{database}]");
    sql.InitialCatalog = database;
    provider = "Microsoft.Data.SqlClient";
    connectionString = sql.ConnectionString;
}
Require(phase != "cleanup", "Cleanup requires a disposable SQL database name.");
Require(initial != File.Exists(statePath), "Unexpected disposable site state.");
#if COLLABORATION_V2
Require(phase != "previous", "Previous phase must use the previous NuGet package.");
#else
Require(phase == "previous", "Only the previous phase may use the previous NuGet package.");
#endif

Directory.CreateDirectory(Path.Combine(root, "wwwroot"));
Directory.CreateDirectory(Path.Combine(root, "Views"));
string configPath = Path.Combine(root, "collaboration-validation.json");
if (initial)
    await File.WriteAllTextAsync(configPath, """{"UMBFY":{"Collaboration":{"Presence":{"HeartbeatInterval":"00:00:25"},"Privacy":{"ShowResourceNames":false}}}}""");
Require(File.Exists(configPath), "Previous site configuration did not survive.");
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
    ["ConnectionStrings:umbracoDbDSN"] = connectionString,
    ["ConnectionStrings:umbracoDbDSN_ProviderName"] = provider,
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
builder.Configuration.AddJsonFile(configPath, optional: false, reloadOnChange: false);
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
    CollaborationOptions options = app.Services.GetRequiredService<IOptionsMonitor<CollaborationOptions>>().CurrentValue;
    Require(options.Presence.HeartbeatInterval == TimeSpan.FromSeconds(25) && !options.Privacy.ShowResourceNames,
        "Existing presence/privacy configuration did not survive.");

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
        Require(content.Save(page).Success && content.Publish(page, ["*"]).Success, "Native page save/publish failed.");
        IContent draft = content.Create("Packaged validation draft", Constants.System.Root, type.Alias);
        Require(content.Save(draft).Success, "Native draft save failed.");
        state = new State(page.Key, draft.Key);
    }
    else
    {
        state = JsonSerializer.Deserialize<State>(await File.ReadAllTextAsync(statePath))
            ?? throw new InvalidOperationException("Missing validation state.");
    }
    IContent existing = content.GetById(state.ResourceKey)
        ?? throw new InvalidOperationException("Native content did not survive restart/upgrade.");
    Require(existing.Name == "Packaged validation page" && existing.Published, "Native published content changed during upgrade.");
    IContent draftPage = content.GetById(state.DraftKey) ?? throw new InvalidOperationException("Native draft did not survive.");
    Require(draftPage.Name == "Packaged validation draft" && !draftPage.Published, "Native draft changed during upgrade.");
    if (provider == "Microsoft.Data.SqlClient")
    {
        await AssertSqlPage(connectionString, existing.Key);
        await AssertSqlPage(connectionString, draftPage.Key);
    }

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
    IEditorialTaskStore tasks = app.Services.GetRequiredService<IEditorialTaskStore>();
    IDiscussionNotificationPreferencesStore preferences = app.Services.GetRequiredService<IDiscussionNotificationPreferencesStore>();
    DiscussionResource resource = new("content", state.ResourceKey);
    if (phase is "fresh" or "upgrade")
    {
        Require(!settings.Get().Enabled && settings.Get().RetentionDays == 90, "Activity is not opt-in by default.");
        Guid actor = Guid.NewGuid(), recipient = Guid.NewGuid();
        DiscussionActor author = new(actor, "Editor");
        DiscussionThread thread = discussions.CreateThread(resource, author, "Persisted packaged discussion", [new(recipient, "mention")]);
        DiscussionReply reply = discussions.AddReply(resource, thread.ThreadKey, author, "Persisted packaged reply")
            ?? throw new InvalidOperationException("Reply failed.");
        Require(preferences.Get(recipient) == DiscussionNotificationPreferences.Default, "New personal preferences must default safely.");
        DiscussionThread task = tasks.CreateTask(resource, author, "Persisted task details",
            new(recipient, "Assignee", "open", "Upgrade task", "high", "2030-01-15"), [new(recipient, "assignment")]);
        Guid readKey = inbox.List(recipient, long.MaxValue, false, 25).Single(n => n.ThreadKey == thread.ThreadKey).Key;
        Guid unreadKey = inbox.List(recipient, long.MaxValue, false, 25).Single(n => n.ThreadKey == task.ThreadKey).Key;
        Require(inbox.Change(recipient, readKey, "read"), "Read notification setup failed.");
        DiscussionThread dismissed = discussions.CreateThread(resource, author, "Dismissed mention", [new(recipient, "mention")]);
        Guid dismissedKey = inbox.List(recipient, long.MaxValue, false, 25).Single(n => n.ThreadKey == dismissed.ThreadKey).Key;
        Require(inbox.Change(recipient, dismissedKey, "dismiss"), "Dismiss notification setup failed.");
        preferences.Set(recipient, new(false, true, false));
        state = state with { TaskKey = task.ThreadKey, ReadKey = readKey, UnreadKey = unreadKey, DismissedKey = dismissedKey };
        settings.Save(new ActivityHistoryOptions { Enabled = false, RetentionDays = 180 });
        // Seed the storage directly for the restart test; this does not imply that the disabled recorder emits activity.
        activity.Append(new ActivityHistoryRow
        {
            ActorKey = actor, ResourceKey = resource.Key, ResourceType = resource.Kind, ThreadKey = thread.ThreadKey,
            EventType = "discussion-created", CreatedUtc = DateTime.UtcNow,
        });
        state = state with { ThreadKey = thread.ThreadKey, ReplyKey = reply.ReplyKey, ActorKey = actor, RecipientKey = recipient };
        Require(content.Save(existing).Success && content.Publish(existing, ["*"]).Success, "Native save/publish failed with V2 installed.");
    }
    Guid threadKey = state.ThreadKey ?? throw new InvalidOperationException("Missing durable discussion key.");
    Guid actorKey = state.ActorKey ?? throw new InvalidOperationException("Missing durable actor key.");
    Guid recipientKey = state.RecipientKey ?? throw new InvalidOperationException("Missing durable recipient key.");
    Require(discussions.FindThread(resource, threadKey)?.Body == "Persisted packaged discussion", "Discussion did not survive.");
    Require(discussions.ListReplies(resource, threadKey, 0, 25)?.Items.Any(r =>
        r.ReplyKey == state.ReplyKey && r.Body == "Persisted packaged reply") == true, "Reply did not survive.");
    Guid taskKey = state.TaskKey ?? throw new InvalidOperationException("Missing task key.");
    EditorialTask? persistedTask = discussions.FindThread(resource, taskKey)?.Task;
    Require(persistedTask is { Title: "Upgrade task", Priority: "high", DueDate: "2030-01-15", State: "open" }
        && persistedTask.AssigneeKey == recipientKey, "Task metadata did not survive.");
    Require(inbox.Find(recipientKey, state.ReadKey!.Value) is { Read: true } read && read.ThreadKey == threadKey,
        "Read notification did not survive.");
    Require(inbox.Find(recipientKey, state.UnreadKey!.Value) is { Read: false } unread && unread.ThreadKey == taskKey,
        "Unread assignment did not survive.");
    Require(inbox.Find(recipientKey, state.DismissedKey!.Value) is null, "Dismissed notification reappeared.");
    Require(inbox.List(recipientKey, long.MaxValue, false, 25).Count == 2 &&
        inbox.List(recipientKey, long.MaxValue, true, 25).Single().Key == state.UnreadKey,
        "Inbox counts or unread filtering changed after restart.");
    Require(inbox.Find(Guid.NewGuid(), state.UnreadKey!.Value) is null, "Notification recipient isolation failed.");
    Require(preferences.Get(recipientKey) == new DiscussionNotificationPreferences(false, true, false), "Personal preferences did not survive.");
    Require(discussions.ListThreads(resource, null, 0, 25).Total == 3, "Duplicate or missing discussions after restart.");
    Require(!settings.Get().Enabled && settings.Get().RetentionDays == 180, "Site activity policy did not survive.");
    Require(activity.List(long.MaxValue, DateTime.UtcNow.AddDays(-1), null, null, null, actorKey)
        .Single().ThreadKey == threadKey, "Activity metadata did not survive.");
#endif
    await File.WriteAllTextAsync(statePath, JsonSerializer.Serialize(state));
    Console.WriteLine("PACKAGED HOST " + phase + ": PASS");
}
finally { await app.StopAsync(); }

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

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
    Require(Convert.ToInt32(await command.ExecuteScalarAsync()) == 1, "Native item not in designated SQL database.");
}

sealed record State(Guid ResourceKey, Guid DraftKey, Guid? ThreadKey = null, Guid? ReplyKey = null,
    Guid? ActorKey = null, Guid? RecipientKey = null, Guid? TaskKey = null, Guid? ReadKey = null,
    Guid? UnreadKey = null, Guid? DismissedKey = null);

public class NoIndexing : DispatchProxy
{
    protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.ReturnType == typeof(bool) ? false : null;
}
