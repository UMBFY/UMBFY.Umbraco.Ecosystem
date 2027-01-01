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

[Collection("Inqivo database hosts")]
public sealed class InqivoLeadUpgradeHostTests(InqivoMigrationHost host) : IClassFixture<InqivoMigrationHost>
{
    [Fact]
    public async Task Upgrade_FromWorkflowState_AddsOnlyEmptyLeadTablesAndPreservesPriorRecords()
    {
        DateTime now = DateTime.UtcNow;
        var form = new InqivoFormDto
        {
            Id = Guid.NewGuid(), SiteRootKey = Guid.NewGuid(), DisplayName = "Upgrade example",
            DraftDefinitionJson = "{\"fields\":[]}", PublishedVersionNumber = 1,
            CreatedUtc = now, UpdatedUtc = now, CreatedBy = Guid.NewGuid(), UpdatedBy = Guid.NewGuid(),
        };
        var version = new InqivoFormVersionDto
        {
            Id = Guid.NewGuid(), FormId = form.Id, VersionNumber = 1, DisplayName = "Original publication",
            DefinitionJson = "{\"fields\":[]}", PublishedUtc = now, PublishedBy = Guid.NewGuid(),
        };
        var submission = new InqivoSubmissionDto
        {
            Id = Guid.NewGuid(), SiteRootKey = form.SiteRootKey, FormId = form.Id, FormVersionId = version.Id,
            IdempotencyKey = Guid.NewGuid(), ValuesSchemaVersion = 1, ValuesJson = "[]", AcceptedUtc = now,
        };
        var consent = new InqivoConsentDto
        {
            Id = Guid.NewGuid(), SubmissionId = submission.Id, FieldId = Guid.NewGuid(),
            Granted = true, Label = "Synthetic consent", HelpText = "Original evidence",
        };
        var audit = new InqivoSubmissionErasureDto
        {
            Id = Guid.NewGuid(), SiteRootKey = form.SiteRootKey, ActorKey = Guid.NewGuid(),
            DeletedUtc = now, ReplayFingerprint = new string('a', 64),
        };
        var workflow = new InqivoWorkflowVersionDto
        {
            Id = Guid.NewGuid(), FormId = form.Id, FormVersionId = version.Id, VersionNumber = 1,
            PublishedUtc = now, PublishedBy = Guid.NewGuid(),
        };
        var execution = new InqivoWorkflowExecutionDto
        {
            Id = Guid.NewGuid(), SubmissionId = submission.Id, WorkflowVersionId = workflow.Id,
            CreatedUtc = now, UpdatedUtc = now,
        };
        using (IScope before = host.Get<IScopeProvider>().CreateScope())
        {
            // Recreate the last approved schema shape in a dedicated disposable host.
            before.Database.Execute("DROP TABLE umbfyInqivoWorkflowLeadOrigin");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadNote");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadWork");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadErasure");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadActivity");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadSubmission");
            before.Database.Execute("DROP TABLE umbfyInqivoLead");
            before.Database.Execute("DROP TABLE umbfyInqivoContact");
            before.Database.Insert(form);
            before.Database.Insert(version);
            before.Database.Insert(submission);
            before.Database.Insert(consent);
            before.Database.Insert(audit);
            before.Database.Insert(workflow);
            before.Database.Insert(execution);
            before.Database.Insert(new InqivoWorkflowOutboxDto
            {
                Id = Guid.NewGuid(), ExecutionId = execution.Id, AvailableUtc = now,
            });
            before.Complete();
        }
        using (ICoreScope migration = host.Get<ICoreScopeProvider>().CreateCoreScope())
        {
            migration.EagerWriteLock(Constants.Locks.KeyValues);
            ExecutedMigrationPlan result = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
                new InqivoPackageMigrationPlan(), InqivoPersistenceConstants.WorkflowPersistenceState);
            Assert.True(result.Successful, result.Exception?.ToString());
            migration.Complete();
        }
        using IScope after = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(1, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoForm"));
        Assert.Equal(1, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoFormVersion"));
        Assert.Equal(1, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoSubmission"));
        Assert.Equal(1, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoConsent"));
        Assert.Equal(1, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoSubmissionErasure"));
        Assert.Equal(1, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowVersion"));
        Assert.Equal(1, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowExecution"));
        Assert.Equal(1, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowOutbox"));
        Assert.Equal(0, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoContact"));
        Assert.Equal(0, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLead"));
        Assert.Equal(0, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLeadSubmission"));
        Assert.Equal(0, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLeadActivity"));
        Assert.Equal(0, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowStep"));
        Assert.Equal(audit.ReplayFingerprint, after.Database.FirstOrDefault<InqivoSubmissionErasureDto>(
            new Sql("SELECT * FROM umbfyInqivoSubmissionErasure WHERE id = @0", audit.Id))!.ReplayFingerprint);
        Assert.Equal(submission.IdempotencyKey, after.Database.FirstOrDefault<InqivoSubmissionDto>(
            new Sql("SELECT * FROM umbfyInqivoSubmission WHERE id = @0", submission.Id))!.IdempotencyKey);
        Assert.Equal(consent.HelpText, after.Database.FirstOrDefault<InqivoConsentDto>(
            new Sql("SELECT * FROM umbfyInqivoConsent WHERE id = @0", consent.Id))!.HelpText);
    }
}
