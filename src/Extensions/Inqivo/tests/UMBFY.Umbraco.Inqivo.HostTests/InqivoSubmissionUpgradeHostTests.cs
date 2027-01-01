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

// A separate class fixture owns a fresh database; the collection prevents concurrent Umbraco host lifetimes.
[Collection("Inqivo database hosts")]
public sealed class InqivoSubmissionUpgradeHostTests(InqivoMigrationHost host) : IClassFixture<InqivoMigrationHost>
{
    [Fact]
    public async Task Upgrade_FromFormsState_CreatesSubmissionTablesWithoutChangingForms()
    {
        // Recreate the prior Forms-only schema shape in this test's disposable, otherwise unused database.
        DateTime now = DateTime.UtcNow;
        var form = new InqivoFormDto
        {
            Id = Guid.NewGuid(), SiteRootKey = Guid.NewGuid(), DisplayName = "Forms-only install",
            DraftDefinitionJson = "{\"fields\":[]}", PublishedVersionNumber = 1,
            CreatedUtc = now, UpdatedUtc = now, CreatedBy = Guid.NewGuid(), UpdatedBy = Guid.NewGuid(),
        };
        var version = new InqivoFormVersionDto
        {
            Id = Guid.NewGuid(), FormId = form.Id, VersionNumber = 1, DisplayName = "Original publication",
            DefinitionJson = "{\"fields\":[]}", PublishedUtc = now, PublishedBy = Guid.NewGuid(),
        };
        using (IScope before = host.Get<IScopeProvider>().CreateScope())
        {
            Assert.Equal(0, before.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoSubmission"));
            Assert.Equal(0, before.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoConsent"));
            before.Database.Execute("DROP TABLE umbfyInqivoWorkflowLeadOrigin");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadNote");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadWork");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadErasure");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadActivity");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadSubmission");
            before.Database.Execute("DROP TABLE umbfyInqivoLead");
            before.Database.Execute("DROP TABLE umbfyInqivoContact");
            before.Database.Execute("DROP TABLE umbfyInqivoWorkflowOutbox");
            before.Database.Execute("DROP TABLE umbfyInqivoWorkflowStep");
            before.Database.Execute("DROP TABLE umbfyInqivoWorkflowExecution");
            before.Database.Execute("DROP TABLE umbfyInqivoWorkflowVersion");
            before.Database.Execute("DROP TABLE umbfyInqivoSubmissionErasure");
            before.Database.Execute("DROP TABLE umbfyInqivoConsent");
            before.Database.Execute("DROP TABLE umbfyInqivoSubmission");
            before.Database.Insert(form);
            before.Database.Insert(version);
            before.Complete();
        }

        using (ICoreScope migration = host.Get<ICoreScopeProvider>().CreateCoreScope())
        {
            migration.EagerWriteLock(Constants.Locks.KeyValues);
            ExecutedMigrationPlan result = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
                new InqivoPackageMigrationPlan(), InqivoPersistenceConstants.InitialFormsState);
            Assert.True(result.Successful, result.Exception?.ToString());
            migration.Complete();
        }

        using IScope after = host.Get<IScopeProvider>().CreateScope();
        Assert.Equal(form.DraftDefinitionJson, after.Database.FirstOrDefault<InqivoFormDto>(
            new Sql("SELECT * FROM umbfyInqivoForm WHERE id = @0", form.Id))!.DraftDefinitionJson);
        Assert.Equal(version.DefinitionJson, after.Database.FirstOrDefault<InqivoFormVersionDto>(
            new Sql("SELECT * FROM umbfyInqivoFormVersion WHERE id = @0", version.Id))!.DefinitionJson);
        after.Database.Insert(new InqivoSubmissionDto
        {
            Id = Guid.NewGuid(), SiteRootKey = form.SiteRootKey, FormId = form.Id, FormVersionId = version.Id,
            IdempotencyKey = Guid.NewGuid(), ValuesSchemaVersion = 1, ValuesJson = "[]", AcceptedUtc = now,
        });
        Assert.Equal(1, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoSubmission"));
        Assert.Equal(0, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoConsent"));
        after.Complete();
    }
}
