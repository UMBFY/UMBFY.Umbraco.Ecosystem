using Microsoft.Data.Sqlite;
using NPoco;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.Internal.Persistence;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Infrastructure.Scoping;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.HostTests;

/// <summary>What differs most between SQLite and SQL Server: changing existing tables, and several servers at once.</summary>
[Collection(ContentStudioHostCollection.Name)]
public sealed class ContentStudioDatabaseHostTests(ContentStudioHost host)
{
    /// <summary>Every column that a later version added to a table that may already have rows.</summary>
    private static readonly (Type Dto, string[] Columns)[] AddedLater =
    [
        (typeof(AiConnectionDto), ["ownerUserKey", "allowedModelsJson"]),
        (typeof(AiCredentialDto), ["oauthTokenRevision", "refreshLeaseExpiresUtc", "refreshLeaseOwner"]),
        (typeof(AiOAuthTransactionDto),
            ["requireIdToken", "oidcMetadataAddress", "expectedConnectionRevision", "expectedCredentialRevision", "expectedOAuthTokenRevision"]),
        (typeof(GenerationJobDto), ["briefText", "jobContextJson", "priority", "aiRouteJson"]),
        (typeof(KnowledgeSourceDto), ["contentFingerprint", "lastError", "itemCount"]),
        (typeof(BusinessDiscoveryApplyDto), ["leaseOwner", "leaseExpiresUtc"]),
        (typeof(BusinessDiscoveryApplyItemDto), ["expectedValue"]),
    ];

    [Fact]
    public void TheSite_RunsOnTheDatabaseThatWasAskedFor()
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(host.UsesSqlServer, scope.Database.DatabaseType != DatabaseType.SQLite);
        string[] tables = [.. scope.SqlContext.SqlSyntax.GetTablesInSchema(scope.Database)];
        Assert.All(AddedLater, t => Assert.Contains(TableOf(t.Dto), tables));
    }

    [Fact]
    public void ContentSaves_UseTheWriterFirstRelationsHandler()
    {
        var handler = Assert.Single(host.Services.GetServices<INotificationHandler<ContentSavedNotification>>()
            .OfType<SqliteWriterFirstNotificationHandler<ContentSavedNotification>>());
        Assert.Equal(SqliteWriterFirstRelations.UmbracoHandlerTypeName, handler.Inner.GetType().FullName);
    }

    [Fact]
    public async Task AnOlderDatabaseWithRows_IsUpgraded_AndKeepsTheRows()
    {
        host.PauseWorker(true);
        using var resume = new Resume(() => host.PauseWorker(false));
        Dictionary<string, int> before = [];
        ExecutedMigrationPlan result;

        // Umbraco upgrades before its scheduled jobs start. Here they run already and write every few seconds, which on
        // SQLite stops a migration that has read and then wants to write for good. So this is the writer from the start.
        using (IScope scope = host.Get<IScopeProvider>().CreateWriteScope())
        {
            foreach ((Type dto, string[] columns) in AddedLater)
            {
                string table = TableOf(dto);
                InsertRow(scope.Database, dto);
                before[table] = Count(scope.Database, table);
                foreach (string column in columns)
                {
                    DropColumn(scope.Database, table, column);
                }
            }

            result = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
                new ContentStudioPackageMigrationPlan(), ContentStudioPackageMigrationPlan.SemanticMappingStep);
            if (result.Successful)
                scope.Complete();
        }

        Assert.True(result.Successful, result.Exception?.ToString());
        using IScope after = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        ILookup<string, string> present = after.SqlContext.SqlSyntax.GetColumnsInSchema(after.Database).ToLookup(c => c.TableName, c => c.ColumnName);
        foreach ((Type dto, string[] columns) in AddedLater)
        {
            string table = TableOf(dto);
            Assert.Equal(before[table], Count(after.Database, table));
            Assert.All(columns, c => Assert.Contains(c, present[table]));
            // The package reads whole rows, so a value that does not fit its property fails here.
            Assert.Equal(before[table], after.Database.Fetch(dto, new Sql($"SELECT * FROM {table}")).Count);
        }

        Assert.All(after.Database.Fetch<GenerationJobDto>(), j => Assert.Equal((10, "", ""), (j.Priority, j.BriefText, j.JobContextJson)));
        Assert.All(after.Database.Fetch<AiOAuthTransactionDto>(), t => Assert.True(t.RequireIdToken));
        Assert.All(after.Database.Fetch<AiCredentialDto>(), c => Assert.Equal((0, Guid.Empty), (c.OAuthTokenRevision, c.RefreshLeaseOwner)));
        Assert.All(after.Database.Fetch<BusinessDiscoveryApplyDto>(), a => Assert.True(a.LeaseExpiresUtc < DateTime.UtcNow));
    }

    [Fact]
    public async Task AProfile_HoldsSeveralTexts_AndATextNeverPointsToAPage()
    {
        BusinessProfileDto profile = NewRow<BusinessProfileDto>();
        profile.DisplayName = "Two texts";
        Guid profileId = profile.Id;
        using (IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true))
        {
            scope.Database.Insert(profile);
        }

        IBusinessProfileStore store = host.Get<IBusinessProfileStore>();
        for (int i = 0; i < 2; i++)
        {
            KnowledgeSourceDto text = NewRow<KnowledgeSourceDto>();
            text.ProfileId = profileId;
            text.SourceKind = KnowledgeSourceKind.Manual;
            text.ContentKey = Guid.Empty;
            text.Culture = "en-US";
            text.Revision = 1;
            await store.InsertKnowledgeSourceAsync(text, NewRow<BusinessAuditDto>());
            Assert.Equal(Guid.Empty, text.ContentKey);

            text.ManualText = $"Text {i}";
            text.Revision = 2;
            Assert.True(await store.UpdateKnowledgeSourceAsync(text, 1, NewRow<BusinessAuditDto>()));
            Assert.Equal(Guid.Empty, (await store.GetKnowledgeSourceAsync(text.Id))!.ContentKey);
        }

        IReadOnlyList<KnowledgeSourceDto> texts = await store.ListKnowledgeSourcesAsync(profileId);
        Assert.Equal(["Text 0", "Text 1"], texts.Select(t => t.ManualText).Order());
        Assert.All(texts, t => Assert.Equal(Guid.Empty, t.ContentKey));
    }

    [Fact]
    public async Task SeveralServers_NeverStartTheSameJobTwice()
    {
        host.PauseWorker(true);
        using var resume = new Resume(() => host.PauseWorker(false));
        IGenerationJobStore store = host.Get<IGenerationJobStore>();
        var created = new HashSet<Guid>();
        for (int i = 0; i < 24; i++)
        {
            GenerationJobDto job = NewRow<GenerationJobDto>();
            job.IdempotencyKey = Guid.NewGuid().ToString("N");
            job.State = "Queued";
            job.Revision = 1;
            job.DeadlineUtc = null;
            job.CancelRequestedUtc = null;
            Assert.True((await store.CreateAsync(job, Audit(job.Id))).Created);
            created.Add(job.Id);
        }

        async Task<List<Guid>> ServerAsync(string name)
        {
            var mine = new List<Guid>();
            while (await store.TryClaimNextAsync(name, DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow) is { } claimed)
            {
                mine.Add(claimed.Id);
                Assert.True(await store.TryHeartbeatAsync(claimed.Id, name, claimed.Revision, DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow));
                Assert.True(await store.TryFailAsync(claimed, name, claimed.Revision, Audit(claimed.Id)));
            }

            return mine;
        }

        List<Guid>[] claims = await Task.WhenAll(Enumerable.Range(1, 6).Select(n => Task.Run(() => ServerAsync($"server-{n}"))));

        Guid[] all = [.. claims.SelectMany(c => c).Where(created.Contains)];
        Assert.Equal(created.Count, all.Length);
        Assert.Equal(created.Count, all.Distinct().Count());
    }

    /// <summary>
    /// The worker polls all the time, also while Umbraco installs or saves. On SQLite any change that it makes breaks a
    /// transaction of somebody else that has read and is about to write.
    /// </summary>
    [Fact]
    public async Task AnEmptyQueue_IsPolled_WithoutDisturbingAnotherTransaction()
    {
        if (host.UsesSqlServer)
            return; // Only SQLite works like this.

        host.PauseWorker(true);
        using var resume = new Resume(() => host.PauseWorker(false));
        IGenerationJobStore store = host.Get<IGenerationJobStore>();
        while (await store.TryClaimNextAsync("test", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow) is { } left)
            Assert.True(await store.TryFailAsync(left, "test", left.Revision, Audit(left.Id)));

        string connectionString = new SqliteConnectionStringBuilder(host.Get<IConfiguration>().GetConnectionString("umbracoDbDSN"))
        {
            Cache = SqliteCacheMode.Private,
            DefaultTimeout = 2,
        }.ConnectionString;
        await using var other = new SqliteConnection(connectionString);
        await other.OpenAsync();
        await using SqliteTransaction transaction = other.BeginTransaction(deferred: true);
        await using SqliteCommand command = other.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM umbracoLock";
        await command.ExecuteScalarAsync();

        await store.RecoverExpiredLeasesAsync(DateTime.UtcNow, 3);
        Assert.Null(await store.TryClaimNextAsync("test", DateTime.UtcNow.AddMinutes(5), DateTime.UtcNow));

        command.CommandText = "UPDATE umbracoLock SET value = value";
        Assert.True(await command.ExecuteNonQueryAsync() > 0);
    }

    private static GenerationJobAuditDto Audit(Guid jobId) => new() { Id = Guid.NewGuid(), JobId = jobId, OccurredUtc = DateTime.UtcNow };

    private static string TableOf(Type dto) => dto.GetCustomAttributes(typeof(TableNameAttribute), true).Cast<TableNameAttribute>().Single().Value;

    private static int Count(IUmbracoDatabase database, string table) => database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {table}");

    private static T NewRow<T>() => (T)NewRow(typeof(T));

    /// <summary>A row with a value in every column that needs one.</summary>
    private static object NewRow(Type dto)
    {
        object row = Activator.CreateInstance(dto)!;
        foreach (var property in dto.GetProperties().Where(p => p.CanWrite))
        {
            if (property.PropertyType == typeof(DateTime))
                property.SetValue(row, DateTime.UtcNow);
            else if (property.PropertyType == typeof(Guid))
                property.SetValue(row, Guid.NewGuid());
        }

        return row;
    }

    private static void InsertRow(IUmbracoDatabase database, Type dto)
    {
        object row = NewRow(dto);
        switch (row)
        {
            case AiConnectionDto or AiCredentialDto:
                // The site made its own.
                Assert.True(Count(database, TableOf(dto)) > 0);
                return;
            case KnowledgeSourceDto source:
                source.ProfileId = InsertNew<BusinessProfileDto>(database).Id;
                break;
            case BusinessDiscoveryApplyItemDto item:
                item.ApplyId = database.ExecuteScalar<Guid>($"SELECT id FROM {ContentStudioPersistenceConstants.BizDiscoveryApplyTableName}");
                break;
        }

        database.Insert(row);
    }

    private static T InsertNew<T>(IUmbracoDatabase database)
    {
        T row = NewRow<T>();
        database.Insert(row);
        return row;
    }

    private static void DropColumn(IUmbracoDatabase database, string table, string column)
    {
        if (database.DatabaseType != DatabaseType.SQLite)
        {
            string? constraint = database.ExecuteScalar<string?>(
                "SELECT d.name FROM sys.default_constraints d JOIN sys.columns c ON c.object_id = d.parent_object_id AND c.column_id = d.parent_column_id "
                + "WHERE d.parent_object_id = OBJECT_ID(@0) AND c.name = @1", table, column);
            if (constraint is not null)
                database.Execute($"ALTER TABLE [{table}] DROP CONSTRAINT [{constraint}]");
        }

        database.Execute($"ALTER TABLE [{table}] DROP COLUMN [{column}]");
    }

    private sealed class Resume(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
}
