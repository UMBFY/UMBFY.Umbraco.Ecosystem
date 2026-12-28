using System.Reflection;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Infrastructure.Search;
using Xunit;

using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>Umbraco keeps static state, so all tests share one site and run one after another.</summary>
[CollectionDefinition(Name)]
public sealed class ContentStudioHostCollection : ICollectionFixture<ContentStudioHost>
{
    public const string Name = "Content Studio host";
}

/// <summary>
/// A running Umbraco site with its own small set of block types, created here and unknown to the package.
/// It uses SQLite, or a new database on SQL Server when <see cref="SqlServerVariable"/> is set.
/// </summary>
public sealed class ContentStudioHost : IAsyncLifetime
{
    public const string English = "en-US";
    public const string Danish = "da-DK";
    public const string German = "de-DE";

    /// <summary>A connection to SQL Server that may create databases. The schema tests use the same variable.</summary>
    private const string SqlServerVariable = "CONTENT_STUDIO_SQLSERVER_CONNECTION";

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"umbfy-cs-host-{Guid.NewGuid():N}");
    private readonly string? _sqlServer = Environment.GetEnvironmentVariable(SqlServerVariable) is { Length: > 0 } value ? value : null;
    private string? _sqlDatabase;
    private WebApplication? _app;

    /// <summary>True when the site runs on SQL Server.</summary>
    public bool UsesSqlServer => _sqlServer is not null;

    public ScriptedAiProvider Ai { get; } = new();
    public IServiceProvider Services => _app!.Services;
    public IUser Admin { get; private set; } = null!;
    public Guid ConnectionId { get; private set; }
    public IContent Home { get; private set; } = null!;
    public IContentType PageType { get; private set; } = null!;
    public IContentType VariantPageType { get; private set; } = null!;

    /// <summary>Has one block grid for all languages; the blocks in it have their own languages.</summary>
    public IContentType SharedGridPageType { get; private set; } = null!;
    public IContentType Hero { get; private set; } = null!;
    /// <summary>The banner for pages without language variants: Umbraco cannot edit a varying block there.</summary>
    public IContentType PlainHero { get; private set; } = null!;
    public IDataType PlainGrid { get; private set; } = null!;
    public IContentType Columns { get; private set; } = null!;
    public IContentType Faq { get; private set; } = null!;
    public IContentType LinkCard { get; private set; } = null!;
    public IContentType Settings { get; private set; } = null!;
    public Guid ConsentId { get; private set; }
    public IDataType Grid { get; private set; } = null!;
    public Guid AreaKey { get; } = Guid.NewGuid();

    public T Get<T>() where T : notnull => Services.GetRequiredService<T>();

    /// <summary>Creates a unique test user without a SQLite read-to-write transaction upgrade.</summary>
    public IUser CreateTestUser(string label)
    {
        string username = $"{label} {Guid.NewGuid():N}";
        string email = $"{Guid.NewGuid():N}@example.invalid";
        IUserService users = Get<IUserService>();
        if (UsesSqlServer)
            return users.CreateUserWithIdentity(username, email);

        // The job runner may write after the user repository's first read. Take the SQLite
        // write lock before that read so setup waits rather than trying to upgrade a stale transaction.
        using ICoreScope scope = Get<ICoreScopeProvider>().CreateCoreScope();
        scope.EagerWriteLock(Constants.Locks.KeyValues);
        IUser user = users.CreateUserWithIdentity(username, email);
        scope.Complete();
        return user;
    }

    /// <summary>A visitor who is not signed in.</summary>
    public HttpClient CreateClient() => _app!.GetTestClient();

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Path.Combine(_root, "wwwroot"));
        Directory.CreateDirectory(Path.Combine(_root, "Views"));
        (string connectionString, string providerName) = await CreateDatabaseAsync();
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = _root,
            EnvironmentName = "Development",
            ApplicationName = typeof(ContentStudioHost).Assembly.GetName().Name,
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
            // Jobs are started without a browser here, so this address says that it is a local test site.
            ["Umbraco:CMS:WebRouting:UmbracoApplicationUrl"] = "https://localhost/",
            ["UMBFY:ContentStudio:Ai:DurableKeyRingAttested"] = "true",
            ["UMBFY:ContentStudio:Ai:AllowedOutboundHosts:0"] = "api.provider.example",
            ["UMBFY:ContentStudio:Ai:Jobs:PollIntervalSeconds"] = "1",
            // All tests share one user, and together they start more jobs than one person may in a day.
            ["UMBFY:ContentStudio:Ai:Jobs:MaxJobsPerUserPerDay"] = "200",
        });
        builder.WebHost.UseTestServer();
        builder.Services.Configure<HostOptions>(o => o.ShutdownTimeout = TimeSpan.FromSeconds(2));
        builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(_root, "keys")));
        builder.Services.AddSingleton<IContentStudioAiProvider>(Ai);
        builder.CreateUmbracoBuilder().AddBackOffice().AddWebsite().AddComposers().Build();

        // Search indexing starts a minute after the site. It reads the list of types again and again, and on SQLite it can
        // put a list from before a save back into the cache: a type that a test has just created is then not found.
        // Tests that search fill the index themselves.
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
        // Writing during that rebuild deadlocks SQLite, so wait for the service itself, not for the level.
        Task? startup = Services.GetServices<IHostedService>().OfType<BackgroundService>()
            .SingleOrDefault(s => s.GetType().Name == "UnattendedUpgradeBackgroundService")?.ExecuteTask;
        if (startup is not null)
            await startup.WaitAsync(TimeSpan.FromSeconds(60));

        IRuntimeState runtime = Get<IRuntimeState>();
        Assert.True(runtime.Level == RuntimeLevel.Run, $"{runtime.Level}: {runtime.BootFailedException}");

        Admin = (await Get<IUserService>().GetAsync(Constants.Security.SuperUserKey))!;
        await CreateSchemaAsync();
        await CreateConnectionAsync();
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

        string name = $"cs_host_{Guid.NewGuid():N}";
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

    private async Task CreateSchemaAsync()
    {
        await Get<ILanguageService>().CreateAsync(new Language(Danish, "Danish"), Admin.Key);
        await Get<ILanguageService>().CreateAsync(new Language(German, "German"), Admin.Key);
        IDataType text = await DataTypeAsync(Constants.DataTypes.Guids.TextstringGuid);
        IDataType area = await DataTypeAsync(Constants.DataTypes.Guids.TextareaGuid);
        IDataType rich = await DataTypeAsync(Constants.DataTypes.Guids.RichtextEditorGuid);
        IDataType image = await DataTypeAsync(Constants.DataTypes.Guids.MediaPicker3SingleImageGuid);

        Settings = await TypeAsync("blockLook", element: true, varies: false, ("cssClass", text, false));
        (string, IDataType, bool)[] banner =
        [
            ("headline", text, true), ("lead", area, false), ("body", rich, false), ("photo", image, true),
            ("photoAlt", text, false), ("linkUrl", text, false),
        ];
        Hero = await TypeAsync("promoBanner", element: true, varies: true, banner);
        PlainHero = await TypeAsync("plainBanner", element: true, varies: false, banner);
        Columns = await TypeAsync("columnRow", element: true, varies: false);
        IContentType question = await TypeAsync("questionItem", element: true, varies: false,
            ("question", text, true), ("answer", rich, true), ("icon", image, false));
        IDataType questions = await CreateDataTypeAsync("Questions", Constants.PropertyEditors.Aliases.BlockList, "Umb.PropertyEditorUi.BlockList", new
        {
            blocks = new[] { new { contentElementTypeKey = question.Key } },
            validationLimit = new { min = 1, max = 5 },
        });
        Faq = await TypeAsync("questionList", element: true, varies: false, ("title", text, false), ("entries", questions, true));
        IDataType link = await CreateDataTypeAsync("Links", Constants.PropertyEditors.Aliases.MultiUrlPicker, "Umb.PropertyEditorUi.MultiUrlPicker", new { });
        IDataType page = await CreateDataTypeAsync("Page", Constants.PropertyEditors.Aliases.ContentPicker, "Umb.PropertyEditorUi.DocumentPicker", new { });
        IDataType pages = await CreateDataTypeAsync("Pages", Constants.PropertyEditors.Aliases.MultiNodeTreePicker, "Umb.PropertyEditorUi.ContentPicker", new
        {
            startNode = new { type = "content" },
        });
        LinkCard = await TypeAsync("linkCard", element: true, varies: false,
            ("headline", text, true), ("target", link, true), ("owner", page, true), ("related", pages, false));
        Grid = await GridAsync("Page grid", Hero);
        PlainGrid = await GridAsync("Plain page grid", PlainHero);
        Task<IDataType> GridAsync(string name, IContentType hero) => CreateDataTypeAsync(name, Constants.PropertyEditors.Aliases.BlockGrid, "Umb.PropertyEditorUi.BlockGrid", new
        {
            gridColumns = 12,
            blocks = new object[]
            {
                new
                {
                    contentElementTypeKey = hero.Key, settingsElementTypeKey = Settings.Key, allowAtRoot = true, allowInAreas = true,
                    columnSpanOptions = new[] { new { columnSpan = 6 }, new { columnSpan = 12 } }, rowMinSpan = 1, rowMaxSpan = 1,
                },
                new
                {
                    contentElementTypeKey = Columns.Key, allowAtRoot = true, allowInAreas = false,
                    columnSpanOptions = new[] { new { columnSpan = 12 } }, rowMinSpan = 1, rowMaxSpan = 1, areaGridColumns = 12,
                    areas = new[] { new { key = AreaKey, alias = "main", columnSpan = 12, rowSpan = 1, minAllowed = 0, specifiedAllowance = Array.Empty<object>() } },
                },
                new
                {
                    contentElementTypeKey = Faq.Key, allowAtRoot = true, allowInAreas = true,
                    columnSpanOptions = new[] { new { columnSpan = 12 } }, rowMinSpan = 1, rowMaxSpan = 1,
                },
                new
                {
                    contentElementTypeKey = LinkCard.Key, allowAtRoot = true, allowInAreas = true,
                    columnSpanOptions = new[] { new { columnSpan = 12 } }, rowMinSpan = 1, rowMaxSpan = 1,
                },
            },
        });

        PageType = await TypeAsync("infoPage", element: false, varies: false, ("sections", PlainGrid, false));
        VariantPageType = await TypeAsync("infoPageMultilingual", element: false, varies: true, ("title", text, true), ("metaTitle", text, false), ("sections", Grid, false));
        SharedGridPageType = await TypeAsync("infoPageShared", element: false, varies: true, ("title", text, true), ("metaTitle", text, false), ("sections", Grid, false));
        SharedGridPageType.PropertyTypes.Single(p => p.Alias == "sections").Variations = ContentVariation.Nothing;
        await Get<IContentTypeService>().UpdateAsync(SharedGridPageType, Admin.Key);
        IContentType home = await TypeAsync("siteHome", element: false, varies: false, []);
        home.AllowedAsRoot = true;
        home.AllowedContentTypes =
        [
            new ContentTypeSort(PageType.Key, 0, PageType.Alias), new ContentTypeSort(VariantPageType.Key, 1, VariantPageType.Alias),
            new ContentTypeSort(SharedGridPageType.Key, 2, SharedGridPageType.Alias),
        ];
        await Get<IContentTypeService>().UpdateAsync(home, Admin.Key);

        IContentService content = Get<IContentService>();
        Home = content.Create("Home", Constants.System.Root, home.Alias);
        Assert.True(content.Save(Home).Success);
        Assert.True(content.Publish(Home, ["*"]).Success);
    }

    private async Task CreateConnectionAsync()
    {
        AiConnectionView connection = await Get<IAiConnectionService>().CreateAsync(
            new AiConnectionWriteRequest
            {
                ProviderId = ScriptedAiProvider.Id,
                DisplayName = "Scripted",
                EndpointBaseUrl = "https://api.provider.example/v1",
                ModelId = "test-model",
                AllowedPictureModels = ["image-model"],
                AuthenticationMode = nameof(AiAuthenticationMode.ApiKeyHeader),
                Secret = "not-a-real-credential-0123456789",
            },
            Admin.Key);
        ConnectionId = connection.Id;
        await GrantConsentAsync();
    }

    public async Task GrantConsentAsync(string? without = null)
    {
        AiConsentView consent = await Get<IAiTransmissionConsentService>().GrantAsync(
            new AiConsentGrantRequest
            {
                ConnectionId = ConnectionId,
                SiteRootKey = Home.Key,
                DataCategories = [.. AiConsentDataCategory.All.Where(c => c != without)],
                PolicyVersion = ContentStudioAiConstants.ConsentPolicyVersion,
                Acknowledged = true,
            },
            Admin.Key);
        ConsentId = consent.Id;
    }

    public async Task RevokeConsentAsync()
    {
        IAiTransmissionConsentService service = Get<IAiTransmissionConsentService>();
        AiConsentView consent = (await service.GetAsync(ConsentId))!;
        await service.RevokeAsync(consent.Id, consent.Revision, Admin.Key);
    }

    public void SetJobOption(string name, string value)
    {
        var configuration = (IConfigurationRoot)Get<IConfiguration>();
        configuration[$"UMBFY:ContentStudio:Ai:Jobs:{name}"] = value;
        configuration.Reload();
    }

    /// <summary>Changes a block type, which the other tests use too. Dispose the result to make it automatic again.</summary>
    public async Task<IAsyncDisposable> ChangeBlockAsync(IContentType block, params (string Alias, string? Use, string? Note)[] fields)
    {
        await SaveAsync(fields);
        return new Undo(() => SaveAsync([]));

        async Task<ComponentIntelligenceEntry> SaveAsync((string Alias, string? Use, string? Note)[] changes)
        {
            ComponentIntelligenceEntry entry = (await Get<IComponentIntelligenceService>().GetEntryAsync(block.Key))!;
            return (await Get<IBlockSettingsService>().SaveAsync(
                block.Key,
                new BlockSettingsWriteRequest
                {
                    Fields = [.. changes.Select(c => new BlockFieldSetting(entry.Properties.Single(p => p.Alias == c.Alias).Key, c.Use, c.Note))],
                    ExpectedRevision = entry.SettingsRevision,
                },
                Admin.Key))!;
        }
    }

    private sealed class Undo(Func<Task> undo) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() => await undo();
    }

    /// <summary>Stops the job worker for a test that needs the queue for itself.</summary>
    public void PauseWorker(bool pause)
    {
        SetJobOption("WorkerEnabled", pause ? "false" : "true");
        // Let a round that already started finish.
        Thread.Sleep(1500);
    }

    public async Task<IDataType> DataTypeAsync(Guid key) => (await Get<IDataTypeService>().GetAsync(key))!;

    public async Task<IDataType> CreateDataTypeAsync(string name, string editorAlias, string ui, object configuration)
    {
        IDataEditor editor = Get<PropertyEditorCollection>()[editorAlias]!;
        IConfigurationEditorJsonSerializer json = Get<IConfigurationEditorJsonSerializer>();
        var type = new DataType(editor, json)
        {
            Name = name,
            EditorUiAlias = ui,
            ConfigurationData = json.Deserialize<Dictionary<string, object>>(System.Text.Json.JsonSerializer.Serialize(configuration))!,
        };
        return await SaveDataTypeAsync(s => s.CreateAsync(type, Admin.Key));
    }

    public Task<IDataType> UpdateDataTypeAsync(IDataType type) => SaveDataTypeAsync(s => s.UpdateAsync(type, Admin.Key));

    /// <summary>
    /// Umbraco reads before it writes here, without a lock. On SQLite that write can never succeed once another
    /// connection (a background job) has written in between: Umbraco retries for ten minutes and then reports
    /// "database is locked". With the write lock taken first, the others wait instead.
    /// </summary>
    private async Task<IDataType> SaveDataTypeAsync(Func<IDataTypeService, Task<Attempt<IDataType, DataTypeOperationStatus>>> save)
    {
        using ICoreScope scope = Get<ICoreScopeProvider>().CreateCoreScope();
        scope.WriteLock(Constants.Locks.ContentTypes);
        Attempt<IDataType, DataTypeOperationStatus> attempt = await save(Get<IDataTypeService>());
        Assert.True(attempt.Success, attempt.Status.ToString());
        scope.Complete();
        return attempt.Result;
    }

    public async Task<IContentType> TypeAsync(
        string alias, bool element, bool varies, params (string Alias, IDataType Type, bool Mandatory)[] properties)
    {
        IShortStringHelper strings = Get<IShortStringHelper>();
        ContentVariation variation = varies ? ContentVariation.Culture : ContentVariation.Nothing;
        var type = new ContentType(strings, Constants.System.Root)
        {
            Key = Guid.NewGuid(), Alias = alias, Name = alias, IsElement = element, Variations = variation,
        };
        type.AddPropertyGroup("content", "Content");
        foreach ((string property, IDataType dataType, bool mandatory) in properties)
        {
            type.AddPropertyType(
                new PropertyType(strings, dataType, property) { Name = property, Mandatory = mandatory, Variations = variation },
                "content");
        }

        var attempt = await Get<IContentTypeService>().CreateAsync(type, Admin.Key);
        Assert.True(attempt.Success, $"{alias}: {attempt.Result}");
        return Get<IContentTypeService>().Get(type.Key)!;
    }

    /// <summary>Answers that indexing is off.</summary>
    public class NoIndexing : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.ReturnType == typeof(bool) ? false : null;
    }
}
