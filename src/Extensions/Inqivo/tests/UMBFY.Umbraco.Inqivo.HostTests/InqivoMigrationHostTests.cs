using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using NPoco;
using UMBFY.Umbraco.Inqivo.Persistence;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Infrastructure.Migrations;
using IScope = Umbraco.Cms.Infrastructure.Scoping.IScope;
using IScopeProvider = Umbraco.Cms.Infrastructure.Scoping.IScopeProvider;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.HostTests;

public sealed class InqivoMigrationHostTests(InqivoMigrationHost host) : IClassFixture<InqivoMigrationHost>
{
    [Fact]
    public void Startup_AppliesOnlyFormsTables_OnRequestedProvider()
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(host.UsesSqlServer, scope.Database.DatabaseType != DatabaseType.SQLite);
        string[] tables = [.. scope.SqlContext.SqlSyntax.GetTablesInSchema(scope.Database)];
        Assert.Equal(
            new[] { "umbfyInqivoForm", "umbfyInqivoFormVersion" },
            tables.Where(t => t.StartsWith("umbfyInqivo", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Replay_PreservesDraftAndPublishedSnapshot()
    {
        InqivoFormDto form = NewForm();
        InqivoFormVersionDto version = NewVersion(form.Id);
        form.PublishedVersionNumber = 1;
        form.DraftDefinitionJson = "{\"description\":\"" + new string('x', 5000) + "\"}";
        Insert(form);
        Insert(version);

        using (ICoreScope scope = host.Get<ICoreScopeProvider>().CreateCoreScope())
        {
            scope.EagerWriteLock(Constants.Locks.KeyValues);
            ExecutedMigrationPlan result = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
                new InqivoPackageMigrationPlan(), string.Empty);
            Assert.True(result.Successful, result.Exception?.ToString());
            scope.Complete();
        }

        using IScope after = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        InqivoFormDto draft = Assert.Single(after.Database.Fetch<InqivoFormDto>(new Sql("SELECT * FROM umbfyInqivoForm WHERE id = @0", form.Id)));
        InqivoFormVersionDto published = Assert.Single(after.Database.Fetch<InqivoFormVersionDto>(new Sql("SELECT * FROM umbfyInqivoFormVersion WHERE id = @0", version.Id)));
        Assert.Equal((form.SiteRootKey, form.DraftDefinitionJson, 1, 1), (draft.SiteRootKey, draft.DraftDefinitionJson, draft.Revision, draft.PublishedVersionNumber.GetValueOrDefault()));
        Assert.Null(draft.ArchivedUtc);
        Assert.Null(draft.ArchivedBy);
        Assert.Equal((version.FormId, version.VersionNumber, version.DefinitionJson), (published.FormId, published.VersionNumber, published.DefinitionJson));
    }

    [Fact]
    public void VersionNumber_IsUniqueWithinForm_AndRequiresExistingParent()
    {
        InqivoFormDto first = NewForm();
        InqivoFormDto second = NewForm();
        Insert(first);
        Insert(second);
        Insert(NewVersion(first.Id));
        Insert(NewVersion(second.Id));

        Exception duplicate = Assert.ThrowsAny<Exception>(() => Insert(NewVersion(first.Id)));
        AssertConstraint(duplicate, unique: true);
        Exception orphan = Assert.ThrowsAny<Exception>(() => Insert(NewVersion(Guid.NewGuid())));
        AssertConstraint(orphan, unique: false);
    }

    [Fact]
    public void DraftRevisionAndSiteScope_SupportAtomicCompareAndSet()
    {
        InqivoFormDto form = NewForm();
        Insert(form);

        using IScope scope = host.Get<IScopeProvider>().CreateScope();
        const string sql = "UPDATE umbfyInqivoForm SET revision = revision + 1 WHERE id = @0 AND siteRootKey = @1 AND revision = @2";
        Assert.Equal(0, scope.Database.Execute(sql, form.Id, Guid.NewGuid(), 1));
        Assert.Equal(0, scope.Database.Execute(sql, form.Id, form.SiteRootKey, 2));
        Assert.Equal(1, scope.Database.Execute(sql, form.Id, form.SiteRootKey, 1));
        Assert.Equal(0, scope.Database.Execute(sql, form.Id, form.SiteRootKey, 1));
        scope.Complete();
    }

    private void Insert<T>(T dto) where T : class
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope();
        scope.Database.Insert(dto);
        scope.Complete();
    }

    private void AssertConstraint(Exception error, bool unique)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (host.UsesSqlServer && current is SqlException sql)
            {
                Assert.True(unique ? sql.Number is 2601 or 2627 : sql.Number == 547, $"Unexpected SQL Server error {sql.Number}");
                return;
            }

            if (!host.UsesSqlServer && current is SqliteException sqlite)
            {
                Assert.Equal(unique ? 2067 : 787, sqlite.SqliteExtendedErrorCode);
                return;
            }
        }

        Assert.Fail($"Expected a provider constraint violation but got {error.GetType().Name}.");
    }

    private static InqivoFormDto NewForm() => new()
    {
        Id = Guid.NewGuid(),
        SiteRootKey = Guid.NewGuid(),
        DisplayName = "Example draft",
        DraftDefinitionJson = "{\"fields\":[]}",
        CreatedUtc = DateTime.UtcNow,
        UpdatedUtc = DateTime.UtcNow,
        CreatedBy = Guid.NewGuid(),
        UpdatedBy = Guid.NewGuid(),
    };

    private static InqivoFormVersionDto NewVersion(Guid formId) => new()
    {
        Id = Guid.NewGuid(),
        FormId = formId,
        VersionNumber = 1,
        DisplayName = "Published example",
        DefinitionJson = "{\"fields\":[]}",
        PublishedUtc = DateTime.UtcNow,
        PublishedBy = Guid.NewGuid(),
    };
}
