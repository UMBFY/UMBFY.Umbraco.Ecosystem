using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Analytics;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Leads;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Application.Workflows;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Leads;
using UMBFY.Umbraco.Inqivo.Domain.Submissions;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Licensing;
using UMBFY.Umbraco.Inqivo.Persistence;
using UMBFY.Umbraco.Inqivo.Persistence.Analytics;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using UMBFY.Umbraco.Inqivo.Persistence.Forms;
using UMBFY.Umbraco.Inqivo.Persistence.Leads;
using UMBFY.Umbraco.Inqivo.Persistence.Submissions;
using UMBFY.Umbraco.Inqivo.Persistence.Workflows;
using UMBFY.Umbraco.Inqivo.Security;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Infrastructure.Migrations;
using IScope = Umbraco.Cms.Infrastructure.Scoping.IScope;
using IScopeProvider = Umbraco.Cms.Infrastructure.Scoping.IScopeProvider;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.HostTests;

[Collection("Inqivo database hosts")]
public sealed partial class InqivoMigrationHostTests(InqivoMigrationHost host) : IClassFixture<InqivoMigrationHost>
{
    private InqivoMigrationHost MultiNodeHost => host;

    [Fact]
    public void Startup_AppliesOnlyApprovedTables_OnRequestedProvider()
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(host.UsesSqlServer, scope.Database.DatabaseType != DatabaseType.SQLite);
        string[] tables = [.. scope.SqlContext.SqlSyntax.GetTablesInSchema(scope.Database)];
        Assert.Equal(
            new[] { "umbfyInqivoConsent", "umbfyInqivoContact", "umbfyInqivoForm", "umbfyInqivoFormVersion", "umbfyInqivoLead", "umbfyInqivoLeadActivity", "umbfyInqivoLeadErasure", "umbfyInqivoLeadNote", "umbfyInqivoLeadSubmission", "umbfyInqivoLeadWork", "umbfyInqivoSubmission", "umbfyInqivoSubmissionErasure", "umbfyInqivoWorkflowExecution", "umbfyInqivoWorkflowLeadOrigin", "umbfyInqivoWorkflowOutbox", "umbfyInqivoWorkflowStep", "umbfyInqivoWorkflowVersion" },
            tables.Where(t => t.StartsWith("umbfyInqivo", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Analytics_AggregatesScopedRetainedFactsByUtcDate_AndTracksErasure()
    {
        QueuedWorkflow completed = CreateQueuedWorkflow();
        var engine = NewEngine(completed, new ManualWorkflowClock(completed.Receipt.AcceptedUtc));
        Assert.Equal(WorkflowProcessResult.Advanced, engine.ProcessNext(completed.Access.SiteRootKey, _ => WorkflowStepOutcome.Succeeded));
        Assert.Equal(WorkflowProcessResult.Completed, engine.ProcessNext(completed.Access.SiteRootKey, _ => WorkflowStepOutcome.Succeeded));
        QueuedWorkflow pending = CreateQueuedWorkflow(completed.Access.SiteRootKey);
        QueuedWorkflow excluded = CreateQueuedWorkflow(completed.Access.SiteRootKey);
        QueuedWorkflow foreign = CreateQueuedWorkflow();
        DateTime today = DateTime.UtcNow.Date;
        DateOnly utc = DateOnly.FromDateTime(today);
        var range = new AnalyticsRange(utc.AddDays(-1), utc.AddDays(1));
        var scopeProvider = host.Get<IScopeProvider>();
        using (IScope scope = scopeProvider.CreateScope())
        {
            foreach (var item in new[] { (completed, today.AddDays(-1)), (pending, today), (excluded, today.AddDays(1)), (foreign, today) })
            {
                scope.Database.Execute("UPDATE umbfyInqivoSubmission SET acceptedUtc = @0 WHERE id = @1", item.Item2, item.Item1.Receipt.Id);
                scope.Database.Execute("UPDATE umbfyInqivoWorkflowExecution SET createdUtc = @0 WHERE id = @1", item.Item2, item.Item1.ExecutionId);
            }
            scope.Complete();
        }

        var leads = new NPocoLeadStore(scopeProvider);
        var open = Success(leads.CreateLead(completed.Access, "Synthetic overdue"));
        open = Success(leads.SetFollowUp(completed.Access, open.Id, open.Revision, utc.AddDays(-1)));
        var won = Success(leads.CreateLead(completed.Access, "Synthetic closed"));
        won = Success(leads.SetFollowUp(completed.Access, won.Id, won.Revision, utc.AddDays(-1)));
        won = Success(leads.ChangeStatus(completed.Access, won.Id, won.Revision, LeadStatus.Won));
        var old = Success(leads.CreateLead(completed.Access, "Outside range"));
        var other = Success(leads.CreateLead(foreign.Access, "Foreign lead"));
        using (IScope scope = scopeProvider.CreateScope())
        {
            foreach (Guid id in new[] { open.Id, won.Id, other.Id })
                scope.Database.Execute("UPDATE umbfyInqivoLead SET createdUtc = @0 WHERE id = @1", today, id);
            scope.Database.Execute("UPDATE umbfyInqivoLead SET createdUtc = @0 WHERE id = @1", today.AddDays(-2), old.Id);
            scope.Complete();
        }
        var analytics = new NPocoAnalyticsStore(scopeProvider);
        SubmissionAnalytics submissions = analytics.Submissions(completed.Access, range);
        Assert.Equal(2L, submissions.Total);
        Assert.Equal(new[] { new AnalyticsDay(utc.AddDays(-1), 1), new AnalyticsDay(utc, 1) }, submissions.Days);
        Assert.Equal(new LeadAnalytics(1, 0, 0, 1, 0, 0, 1), analytics.Leads(completed.Access, range, today));
        Assert.Equal(new WorkflowAnalytics(1, 0, 1, 0, 0), analytics.Workflows(completed.Access, range));
        Assert.Equal(1L, analytics.Submissions(foreign.Access, range).Total);
        Assert.Equal(new LeadAnalytics(1, 0, 0, 0, 0, 0, 0), analytics.Leads(foreign.Access, range, today));
        Assert.Equal(new WorkflowAnalytics(1, 0, 0, 0, 0), analytics.Workflows(foreign.Access, range));

        var erases = new NPocoSubmissionErasureStore(scopeProvider);
        Assert.Equal(FormOperationStatus.Success, erases.Erase(completed.Access, completed.Attempt.FormId, completed.Receipt.Id));
        submissions = analytics.Submissions(completed.Access, range);
        Assert.Equal(1L, submissions.Total);
        Assert.Equal(0L, submissions.Days[0].Count);
        Assert.Equal(new WorkflowAnalytics(1, 0, 0, 0, 0), analytics.Workflows(completed.Access, range));
        Assert.Equal(1L, analytics.Submissions(completed.Access, new(utc, utc.AddDays(1))).Total);
        Assert.Equal(0L, analytics.Submissions(NewAccess(), range).Total);
    }

    [Fact]
    public void LeadFoundation_SeparatesIdentityAndOpportunity_AndScopesMetadataAndAssociations()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        FormSiteAccess access = queued.Access;
        FormSiteAccess foreign = NewAccess();
        using IServiceScope services = host.Services.CreateScope();
        var store = services.ServiceProvider.GetRequiredService<NPocoLeadStore>();
        var contact = Success(store.CreateContact(access, "Synthetic contact", "person@example.invalid", null));
        var duplicate = Success(store.CreateContact(access, "Another contact", "person@example.invalid", null));
        Assert.NotEqual(contact.Id, duplicate.Id);
        Assert.Equal(FormOperationStatus.NotFound, store.GetContact(foreign, contact.Id).Status);
        Assert.Equal(FormOperationStatus.Invalid, store.CreateContact(access, new string('x', 201), null, null).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.CreateLead(foreign, "Foreign lead", contact.Id).Status);

        var lead = Success(store.CreateLead(access, "Independently entered lead", contact.Id));
        var other = Success(store.CreateLead(access, "Unassociated lead"));
        var foreignLead = Success(store.CreateLead(foreign, "Foreign lead"));
        Assert.Null(other.ContactId);
        Assert.Equal((int)LeadStatus.New, lead.Status);
        Assert.Equal(FormOperationStatus.NotFound, store.GetLead(foreign, lead.Id).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.ChangeStatus(foreign, lead.Id, 1, LeadStatus.Won).Status);
        Assert.Equal(FormOperationStatus.Invalid, store.ChangeStatus(access, lead.Id, 1, (LeadStatus)99).Status);

        foreach (LeadStatus status in new[] { LeadStatus.Contacted, LeadStatus.Qualified, LeadStatus.Won, LeadStatus.Lost })
        {
            int revision = lead.Revision;
            lead = Success(store.ChangeStatus(access, lead.Id, revision, status));
            Assert.Equal((int)status, lead.Status);
            Assert.Equal(revision + 1, lead.Revision);
            Assert.Equal(FormOperationStatus.Conflict, store.ChangeStatus(access, lead.Id, revision, LeadStatus.New).Status);
            Assert.Equal(lead.Revision, Success(store.ChangeStatus(access, lead.Id, lead.Revision, status)).Revision);
        }

        Assert.Equal(FormOperationStatus.NotFound, store.LinkSubmission(foreign, foreignLead.Id, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(FormOperationStatus.NotFound, store.LinkSubmission(access, foreignLead.Id, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(FormOperationStatus.NotFound, store.LinkSubmission(access, lead.Id, Guid.NewGuid(), queued.Receipt.Id));
        Assert.Equal(FormOperationStatus.NotFound, store.LinkSubmission(access, lead.Id, queued.Attempt.FormId, Guid.NewGuid()));
        Assert.Equal(FormOperationStatus.Success, store.LinkSubmission(access, lead.Id, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(FormOperationStatus.Success, store.LinkSubmission(access, lead.Id, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(FormOperationStatus.Conflict, store.LinkSubmission(access, other.Id, queued.Attempt.FormId, queued.Receipt.Id));
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(new InqivoLeadSubmissionDto
        {
            Id = Guid.NewGuid(), SiteRootKey = access.SiteRootKey, LeadId = other.Id, SubmissionId = queued.Receipt.Id,
        })), unique: true);
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(new InqivoLeadSubmissionDto
        {
            Id = Guid.NewGuid(), SiteRootKey = access.SiteRootKey, LeadId = lead.Id, SubmissionId = Guid.NewGuid(),
        })), unique: false);

        Assert.Empty(store.History(foreign, lead.Id, 1, 20).Items);
        var history = store.History(access, lead.Id, 1, 20).Items;
        Assert.Equal(new[] { 5, 4, 3, 2, 1 }, history.Select(item => item.Revision));
        Assert.All(history, item =>
        {
            Assert.Equal(access.SiteRootKey, item.SiteRootKey);
            Assert.Equal(access.ActorKey, item.ActorKey);
            Assert.Equal(lead.Id, item.LeadId);
        });
        Assert.Null(history.Last().PreviousStatus);
        Assert.Equal((int)LeadActivityKind.Created, history.Last().Kind);
        Assert.Equal((int)LeadStatus.Won, history.First().PreviousStatus);
        Assert.Equal((int)LeadStatus.Lost, history.First().CurrentStatus);

        var erases = services.ServiceProvider.GetRequiredService<ISubmissionErasureStore>();
        Assert.Equal(FormOperationStatus.Success, erases.Erase(access, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(FormOperationStatus.NotFound, store.LinkSubmission(access, lead.Id, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(0, CountAssociations(queued.Receipt.Id));
        Assert.Equal(5, store.History(access, lead.Id, 1, 20).Items.Count);
        Assert.Equal(contact.Id, Success(store.GetContact(access, contact.Id)).Id);
        Assert.Equal(lead.Id, Success(store.GetLead(access, lead.Id)).Id);
        AssertWorkflowRecords(queued.ExecutionId, 0);
    }

    [Fact]
    public void LeadManagement_SearchAndEditAreScoped_AndErasurePreservesIndependentData()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        FormSiteAccess access = queued.Access;
        FormSiteAccess foreign = NewAccess();
        using IServiceScope services = host.Services.CreateScope();
        var store = services.ServiceProvider.GetRequiredService<NPocoLeadStore>();
        var contact = Success(store.CreateContact(access, "Contact 100%_sample", "initial@example.invalid", null));
        _ = Success(store.CreateContact(access, "Contact 100XXsample", null, null));
        var other = Success(store.CreateContact(foreign, "Foreign contact 100%_sample", null, null));
        Assert.Equal(contact.Id, Assert.Single(store.ListContacts(access, 1, 20, "%_").Items).Id);
        Assert.DoesNotContain(store.ListContacts(access, 1, 20, "").Items, item => item.Id == other.Id);

        Assert.Equal(FormOperationStatus.NotFound, store.UpdateContact(foreign, contact.Id, contact.UpdatedUtc, "Not allowed", null, null).Status);
        var edited = Success(store.UpdateContact(access, contact.Id, contact.UpdatedUtc, "Edited Contact", "new@example.invalid", "123"));
        Assert.Equal("new@example.invalid", edited.Email);
        Assert.Equal(FormOperationStatus.Conflict, store.UpdateContact(access, contact.Id, contact.UpdatedUtc, "Stale", null, null).Status);
        var lead = Success(store.CreateLead(access, "Original lead", contact.Id));
        Assert.Equal(FormOperationStatus.NotFound, store.UpdateLead(access, lead.Id, lead.Revision, "Invalid", other.Id, LeadStatus.Won).Status);
        Assert.Equal(FormOperationStatus.Conflict, store.DeleteContact(access, contact.Id, edited.UpdatedUtc));
        lead = Success(store.UpdateLead(access, lead.Id, lead.Revision, "Qualified opportunity", contact.Id, LeadStatus.Qualified));
        Assert.Equal((int)LeadStatus.Qualified, lead.Status);
        Assert.Equal(lead.Id, Assert.Single(store.ListLeads(access, 1, 20, "qualified", LeadStatus.Qualified).Items).Id);
        Assert.Empty(store.ListLeads(access, 1, 20, "", LeadStatus.New).Items);
        Assert.Empty(store.ListLeads(foreign, 1, 20, "", null).Items);
        Assert.Equal(new[] { 2, 1 }, store.History(access, lead.Id, 1, 20).Items.Select(item => item.Revision));
        Assert.Equal(FormOperationStatus.Conflict, store.DeleteLead(access, lead.Id, 1));
        Assert.Equal(FormOperationStatus.NotFound, store.DeleteLead(foreign, lead.Id, lead.Revision));

        Assert.Equal(FormOperationStatus.Success, store.LinkSubmission(access, lead.Id, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(queued.Receipt.Id, Assert.Single(Success(store.ListAssociations(access, lead.Id, 1, 20)).Items).SubmissionId);
        Assert.Equal(FormOperationStatus.NotFound, store.ListAssociations(foreign, lead.Id, 1, 20).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.UnlinkSubmission(foreign, lead.Id, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(FormOperationStatus.Success, store.UnlinkSubmission(access, lead.Id, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(0, CountAssociations(queued.Receipt.Id));
        Assert.Equal(FormOperationStatus.Success, store.LinkSubmission(access, lead.Id, queued.Attempt.FormId, queued.Receipt.Id));

        Assert.Equal(FormOperationStatus.Success, store.DeleteLead(access, lead.Id, lead.Revision));
        Assert.Equal(FormOperationStatus.NotFound, store.GetLead(access, lead.Id).Status);
        Assert.Equal(0, CountAssociations(queued.Receipt.Id));
        Assert.Empty(store.History(access, lead.Id, 1, 20).Items);
        Assert.Equal(queued.Receipt.Id, Assert.Single(ReadSubmissions(queued.Attempt.FormId)).Id);
        Assert.Equal(queued.ExecutionId, AssertQueuedWorkflow(queued.Receipt, queued.Version.Id, queued.Definition));
        Assert.Single(ReadConsents(queued.Receipt.Id));
        Assert.Equal(edited.Id, Success(store.GetContact(access, contact.Id)).Id);
        Assert.Equal(FormOperationStatus.NotFound, store.DeleteContact(foreign, contact.Id, edited.UpdatedUtc));
        Assert.Equal(FormOperationStatus.Conflict, store.DeleteContact(access, contact.Id, contact.UpdatedUtc));
        Assert.Equal(FormOperationStatus.Success, store.DeleteContact(access, contact.Id, edited.UpdatedUtc));
        Assert.Equal(FormOperationStatus.NotFound, store.GetContact(access, contact.Id).Status);
    }

    [Fact]
    public void LeadFollowUp_AssignmentNotesFiltersAndErasureAreScopedAndRevisionFenced()
    {
        var store = new NPocoLeadStore(host.Get<IScopeProvider>());
        FormSiteAccess access = NewAccess(), foreign = NewAccess();
        var contact = Success(store.CreateContact(access, "Independent identity", null, null));
        var lead = Success(store.CreateLead(access, "First opportunity", contact.Id));
        var unassigned = Success(store.CreateLead(access, "Unassigned opportunity"));
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.Empty(store.ListLeads(access, 1, 20, "", null, LeadWorkFilter.Mine).Items);
        Assert.Equal(2, store.ListLeads(access, 1, 20, "", null, LeadWorkFilter.Unassigned).Total);
        Assert.Equal(FormOperationStatus.NotFound, store.Assign(foreign, lead.Id, 1, access.ActorKey).Status);
        lead = Success(store.Assign(access, lead.Id, 1, access.ActorKey));
        Assert.Equal(2, lead.Revision);
        Assert.Equal(lead.Revision, Success(store.Assign(access, lead.Id, lead.Revision, access.ActorKey)).Revision);
        Assert.Equal(lead.Id, Assert.Single(store.ListLeads(access, 1, 20, "", null, LeadWorkFilter.Mine).Items).Id);
        Assert.Equal(unassigned.Id, Assert.Single(store.ListLeads(access, 1, 20, "", null, LeadWorkFilter.Unassigned).Items).Id);
        Assert.Equal(FormOperationStatus.Conflict, store.SetFollowUp(access, lead.Id, 1, today).Status);
        lead = Success(store.SetFollowUp(access, lead.Id, lead.Revision, today.AddDays(-1)));
        Assert.Equal(lead.Id, Assert.Single(store.ListLeads(access, 1, 20, "", null, LeadWorkFilter.Overdue).Items).Id);
        lead = Success(store.SetFollowUp(access, lead.Id, lead.Revision, today.AddDays(1)));
        Assert.Empty(store.ListLeads(access, 1, 20, "", null, LeadWorkFilter.Overdue).Items);
        Assert.Equal(lead.Id, Assert.Single(store.ListLeads(access, 1, 20, "", null, LeadWorkFilter.Upcoming).Items).Id);
        Assert.Equal(today.AddDays(1), DateOnly.FromDateTime(Success(store.GetWork(access, lead.Id)).FollowUpDueUtc!.Value));
        Assert.Equal(FormOperationStatus.NotFound, store.GetWork(foreign, lead.Id).Status);
        Assert.Equal(FormOperationStatus.Invalid, store.AddNote(access, lead.Id, lead.Revision, new string('x', 2001)).Status);
        lead = Success(store.AddNote(access, lead.Id, lead.Revision, "Private note\nSecond line"));
        var note = Assert.Single(Success(store.ListNotes(access, lead.Id, 1, 20)).Items);
        Assert.Equal("Private note\nSecond line", note.Body);
        Assert.Equal(FormOperationStatus.NotFound, store.ListNotes(foreign, lead.Id, 1, 20).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.DeleteNote(access, unassigned.Id, note.Id, unassigned.Revision).Status);
        Assert.Equal(FormOperationStatus.Conflict, store.DeleteNote(access, lead.Id, note.Id, lead.Revision - 1).Status);
        lead = Success(store.DeleteNote(access, lead.Id, note.Id, lead.Revision));
        Assert.Empty(Success(store.ListNotes(access, lead.Id, 1, 20)).Items);
        Assert.Equal((int)LeadActivityKind.NoteRemoved, store.History(access, lead.Id, 1, 20).Items.First().Kind);
        Assert.Equal((int)LeadErasureKind.Note, Assert.Single(store.ErasureHistory(access, 1, 20).Items).Kind);
        lead = Success(store.ChangeStatus(access, lead.Id, lead.Revision, LeadStatus.Won));
        Assert.Empty(store.ListLeads(access, 1, 20, "", null, LeadWorkFilter.Upcoming).Items);
        lead = Success(store.AddNote(access, lead.Id, lead.Revision, "Another private note"));
        Assert.Equal(FormOperationStatus.Success, store.DeleteLead(access, lead.Id, lead.Revision));
        Assert.Equal(FormOperationStatus.Success, store.DeleteContact(access, contact.Id, Success(store.GetContact(access, contact.Id)).UpdatedUtc));
        Assert.Equal(3, store.ErasureHistory(access, 1, 20).Total);
        Assert.Empty(store.ErasureHistory(foreign, 1, 20).Items);
        using IScope check = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(0, check.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLeadNote WHERE leadId = @0", lead.Id));
        Assert.Equal(0, check.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLeadWork WHERE leadId = @0", lead.Id));
    }

    [Fact]
    public void LeadErasureAuditFailure_RollsBackNoteAndLeadDeletion()
    {
        var store = new NPocoLeadStore(host.Get<IScopeProvider>());
        var access = NewAccess();
        var lead = Success(store.CreateLead(access, "Rollback opportunity"));
        lead = Success(store.Assign(access, lead.Id, lead.Revision, access.ActorKey));
        lead = Success(store.AddNote(access, lead.Id, lead.Revision, "Retained on failure"));
        var note = Assert.Single(Success(store.ListNotes(access, lead.Id, 1, 20)).Items);
        const string trigger = "inqivo_test_fail_lead_audit";
        using (IScope setup = host.Get<IScopeProvider>().CreateScope())
        {
            setup.Database.Execute(host.UsesSqlServer
                ? $"CREATE TRIGGER {trigger} ON umbfyInqivoLeadErasure AFTER INSERT AS BEGIN THROW 51000, 'Synthetic audit failure', 1; END"
                : $"CREATE TRIGGER {trigger} BEFORE INSERT ON umbfyInqivoLeadErasure BEGIN SELECT RAISE(ABORT, 'Synthetic audit failure'); END");
            setup.Complete();
        }
        try
        {
            Assert.ThrowsAny<Exception>(() => store.DeleteNote(access, lead.Id, note.Id, lead.Revision));
            Assert.ThrowsAny<Exception>(() => store.DeleteLead(access, lead.Id, lead.Revision));
            Assert.Equal(lead.Revision, Success(store.GetLead(access, lead.Id)).Revision);
            Assert.Equal(note.Id, Assert.Single(Success(store.ListNotes(access, lead.Id, 1, 20)).Items).Id);
            Assert.Equal(access.ActorKey, Success(store.GetWork(access, lead.Id)).AssignedUserKey);
            Assert.Equal(3, store.History(access, lead.Id, 1, 20).Total);
            Assert.Empty(store.ErasureHistory(access, 1, 20).Items);
        }
        finally
        {
            using IScope cleanup = host.Get<IScopeProvider>().CreateScope();
            cleanup.Database.Execute($"DROP TRIGGER {trigger}");
            cleanup.Complete();
        }
    }

    [Fact]
    public void FailedLeadErase_RollsBackLinksAndActivity()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var store = new NPocoLeadStore(host.Get<IScopeProvider>());
        var lead = Success(store.CreateLead(queued.Access, "Independent opportunity"));
        Assert.Equal(FormOperationStatus.Success, store.LinkSubmission(queued.Access, lead.Id, queued.Attempt.FormId, queued.Receipt.Id));
        const string trigger = "inqivo_test_fail_lead_delete";
        using (IScope setup = host.Get<IScopeProvider>().CreateScope())
        {
            string sql = host.UsesSqlServer
                ? $"CREATE TRIGGER {trigger} ON umbfyInqivoLead AFTER DELETE AS BEGIN THROW 51000, 'Synthetic lead deletion failure', 1; END"
                : $"CREATE TRIGGER {trigger} BEFORE DELETE ON umbfyInqivoLead BEGIN SELECT RAISE(ABORT, 'Synthetic lead deletion failure'); END";
            setup.Database.Execute(sql);
            setup.Complete();
        }
        try
        {
            Assert.ThrowsAny<Exception>(() => store.DeleteLead(queued.Access, lead.Id, lead.Revision));
            Assert.Equal(1, CountAssociations(queued.Receipt.Id));
            Assert.Single(store.History(queued.Access, lead.Id, 1, 20).Items);
            Assert.Equal(lead.Id, Success(store.GetLead(queued.Access, lead.Id)).Id);
            Assert.Equal(queued.Receipt.Id, Assert.Single(ReadSubmissions(queued.Attempt.FormId)).Id);
        }
        finally
        {
            using IScope cleanup = host.Get<IScopeProvider>().CreateScope();
            cleanup.Database.Execute($"DROP TRIGGER {trigger}");
            cleanup.Complete();
        }
        Assert.Equal(FormOperationStatus.Success, store.DeleteLead(queued.Access, lead.Id, lead.Revision));
        Assert.Equal(0, CountAssociations(queued.Receipt.Id));
    }

    [Fact]
    public async Task LeadManagement_ApplicationRequiresIndependentGrantsAndSubmissionRead()
    {
        FormSiteAccess access = NewAccess();
        var grants = new LeadGrants(access);
        var submissions = new LeadSubmissionGrant(null);
        var management = new LeadManagement(grants, submissions, new WorkerEntitlements(pro: true));
        int executed = 0;
        FormOperationStatus Operation(FormSiteAccess _) { executed++; return FormOperationStatus.Success; }
        Assert.Equal(FormOperationStatus.Forbidden, await management.ExecuteStatusAsync(access.SiteRootKey, LeadGrant.Manage, false, Operation, default));
        Assert.Equal(FormOperationStatus.Forbidden, await management.ExecuteErasureAsync(access.SiteRootKey, Operation, default));
        Assert.Equal(FormOperationStatus.Forbidden, await management.ExecuteStatusAsync(access.SiteRootKey, LeadGrant.View, true, Operation, default));
        grants.Manage = true;
        Assert.Equal(FormOperationStatus.Success, await management.ExecuteStatusAsync(access.SiteRootKey, LeadGrant.Manage, false, Operation, default));
        Assert.Equal(FormOperationStatus.Forbidden, await management.ExecuteStatusAsync(access.SiteRootKey, LeadGrant.Manage, true, Operation, default));
        submissions.Access = new(access.SiteRootKey, Guid.NewGuid());
        Assert.Equal(FormOperationStatus.Forbidden, await management.ExecuteStatusAsync(access.SiteRootKey, LeadGrant.Manage, true, Operation, default));
        submissions.Access = access;
        Assert.Equal(FormOperationStatus.Success, await management.ExecuteStatusAsync(access.SiteRootKey, LeadGrant.Manage, true, Operation, default));
        grants.Manage = false;
        grants.Delete = true;
        Assert.Equal(FormOperationStatus.Success, await management.ExecuteErasureAsync(access.SiteRootKey, Operation, default));
        Assert.Equal(FormOperationStatus.Forbidden, await management.ExecuteStatusAsync(access.SiteRootKey, LeadGrant.Manage, false, Operation, default));
        grants.View = false;
        Assert.Equal(FormOperationStatus.Forbidden, await management.ExecuteErasureAsync(access.SiteRootKey, Operation, default));
        Assert.Equal(3, executed);
    }

    private sealed class LeadGrants(FormSiteAccess access) : ILeadAccessResolver
    {
        public bool View { get; set; } = true;
        public bool Manage { get; set; }
        public bool Delete { get; set; }
        public bool CanView() => View;
        public Task<FormSiteAccess?> ResolveAsync(Guid root, LeadGrant grant, CancellationToken ct) =>
            Task.FromResult<FormSiteAccess?>(root == access.SiteRootKey && View &&
                (grant == LeadGrant.View || grant == LeadGrant.Manage && Manage || grant == LeadGrant.Delete && Delete) ? access : null);
    }

    private sealed class LeadSubmissionGrant(FormSiteAccess? access) : ISubmissionAccessResolver
    {
        public FormSiteAccess? Access { get; set; } = access;
        public bool CanRead() => Access is not null;
        public Task<FormSiteAccess?> ResolveReadAsync(Guid root, CancellationToken ct) => Task.FromResult(Access);
    }

    [Fact]
    public async Task LeadAssociation_ConcurrentErasureCannotLeaveDanglingLink()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var store = new NPocoLeadStore(host.Get<IScopeProvider>());
        var lead = Success(store.CreateLead(queued.Access, "Concurrent lead"));
        using var start = new Barrier(2);
        Task<FormOperationStatus> link = Task.Run(() =>
        {
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return new NPocoLeadStore(host.Get<IScopeProvider>()).LinkSubmission(queued.Access, lead.Id,
                queued.Attempt.FormId, queued.Receipt.Id);
        });
        Task<FormOperationStatus> erase = Task.Run(() =>
        {
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return new NPocoSubmissionErasureStore(host.Get<IScopeProvider>()).Erase(queued.Access,
                queued.Attempt.FormId, queued.Receipt.Id);
        });
        await Task.WhenAll(link, erase);
        Assert.Equal(FormOperationStatus.Success, await erase);
        Assert.Contains(await link, new[] { FormOperationStatus.Success, FormOperationStatus.NotFound });
        Assert.Equal(0, CountAssociations(queued.Receipt.Id));
        Assert.Single(store.History(queued.Access, lead.Id, 1, 20).Items);
    }

    [Fact]
    public void LeadActivityFailure_RollsBackLeadCreationAndStatusChange()
    {
        FormSiteAccess access = NewAccess();
        var store = new NPocoLeadStore(host.Get<IScopeProvider>());
        var lead = Success(store.CreateLead(access, "Existing opportunity"));
        const string trigger = "inqivo_test_fail_lead_activity";
        using (IScope setup = host.Get<IScopeProvider>().CreateScope())
        {
            string sql = host.UsesSqlServer
                ? $"CREATE TRIGGER {trigger} ON umbfyInqivoLeadActivity AFTER INSERT AS BEGIN THROW 51000, 'Synthetic activity failure', 1; END"
                : $"CREATE TRIGGER {trigger} BEFORE INSERT ON umbfyInqivoLeadActivity BEGIN SELECT RAISE(ABORT, 'Synthetic activity failure'); END";
            setup.Database.Execute(sql);
            setup.Complete();
        }
        try
        {
            Assert.ThrowsAny<Exception>(() => store.CreateLead(access, "Failed opportunity"));
            Assert.ThrowsAny<Exception>(() => store.ChangeStatus(access, lead.Id, 1, LeadStatus.Qualified));
            Assert.Equal(1, Success(store.GetLead(access, lead.Id)).Revision);
            Assert.Equal((int)LeadStatus.New, Success(store.GetLead(access, lead.Id)).Status);
            Assert.Single(store.History(access, lead.Id, 1, 20).Items);
            using IScope check = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
            Assert.Equal(1, check.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLead WHERE siteRootKey = @0", access.SiteRootKey));
        }
        finally
        {
            using IScope cleanup = host.Get<IScopeProvider>().CreateScope();
            cleanup.Database.Execute($"DROP TRIGGER {trigger}");
            cleanup.Complete();
        }

        Assert.Equal(2, Success(store.ChangeStatus(access, lead.Id, 1, LeadStatus.Qualified)).Revision);
    }

    private int CountAssociations(Guid submissionId)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        return scope.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLeadSubmission WHERE submissionId = @0", submissionId);
    }

    [Fact]
    public async Task Replay_PreservesDraftPublishedSnapshotAndSubmissionEvidence()
    {
        InqivoFormDto form = NewForm();
        InqivoFormVersionDto version = NewVersion(form.Id);
        form.PublishedVersionNumber = 1;
        form.DraftDefinitionJson = "{\"description\":\"" + new string('x', 5000) + "\"}";
        Insert(form);
        Insert(version);
        InqivoSubmissionDto submission = NewSubmission(form, version);
        Insert(submission);
        var consent = new InqivoConsentDto
        {
            Id = Guid.NewGuid(), SubmissionId = submission.Id, FieldId = Guid.NewGuid(),
            Granted = true, Label = "Sample consent text", HelpText = "Sample help",
        };
        Insert(consent);
        var snapshot = NewWorkflowVersion(form.Id, version.Id);
        Insert(snapshot);
        var workflow = InsertWorkflowRecords(submission.Id, snapshot.Id);

        var access = new FormSiteAccess(form.SiteRootKey, Guid.NewGuid());
        var leads = new NPocoLeadStore(host.Get<IScopeProvider>());
        var contact = Success(leads.CreateContact(access, "Replay contact", null, null));
        var lead = Success(leads.CreateLead(access, "Replay opportunity", contact.Id));
        Assert.Equal(FormOperationStatus.Success, leads.LinkSubmission(access, lead.Id, form.Id, submission.Id));

        using (ICoreScope scope = host.Get<ICoreScopeProvider>().CreateCoreScope())
        {
            scope.EagerWriteLock(Constants.Locks.KeyValues);
            ExecutedMigrationPlan result = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
                new InqivoPackageMigrationPlan(), string.Empty);
            Assert.True(result.Successful, result.Exception?.ToString());
            scope.Complete();
        }

        Assert.Equal(contact.Id, Success(leads.GetContact(access, contact.Id)).Id);
        Assert.Equal(lead.Id, Success(leads.GetLead(access, lead.Id)).Id);
        Assert.Single(leads.History(access, lead.Id, 1, 20).Items);
        Assert.Equal(1, CountAssociations(submission.Id));
        using IScope after = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        InqivoFormDto draft = Assert.Single(after.Database.Fetch<InqivoFormDto>(new Sql("SELECT * FROM umbfyInqivoForm WHERE id = @0", form.Id)));
        InqivoFormVersionDto published = Assert.Single(after.Database.Fetch<InqivoFormVersionDto>(new Sql("SELECT * FROM umbfyInqivoFormVersion WHERE id = @0", version.Id)));
        Assert.Equal((form.SiteRootKey, form.DraftDefinitionJson, 1, 1), (draft.SiteRootKey, draft.DraftDefinitionJson, draft.Revision, draft.PublishedVersionNumber.GetValueOrDefault()));
        Assert.Null(draft.ArchivedUtc);
        Assert.Null(draft.ArchivedBy);
        Assert.Equal((version.FormId, version.VersionNumber, version.DefinitionJson), (published.FormId, published.VersionNumber, published.DefinitionJson));
        InqivoSubmissionDto retained = Assert.Single(after.Database.Fetch<InqivoSubmissionDto>(
            new Sql("SELECT * FROM umbfyInqivoSubmission WHERE id = @0", submission.Id)));
        Assert.Equal((submission.SiteRootKey, submission.FormId, submission.FormVersionId, submission.ValuesJson),
            (retained.SiteRootKey, retained.FormId, retained.FormVersionId, retained.ValuesJson));
        InqivoConsentDto evidence = Assert.Single(after.Database.Fetch<InqivoConsentDto>(
            new Sql("SELECT * FROM umbfyInqivoConsent WHERE submissionId = @0", submission.Id)));
        Assert.Equal((consent.FieldId, consent.Granted, consent.Label, consent.HelpText),
            (evidence.FieldId, evidence.Granted, evidence.Label, evidence.HelpText));
        var workflowSnapshot = Assert.Single(after.Database.Fetch<InqivoWorkflowVersionDto>(
            new Sql("SELECT * FROM umbfyInqivoWorkflowVersion WHERE id = @0", snapshot.Id)));
        Assert.Equal(snapshot.DefinitionJson, workflowSnapshot.DefinitionJson);
        Assert.Equal(snapshot.Id, after.Database.FirstOrDefault<InqivoWorkflowExecutionDto>(
            new Sql("SELECT * FROM umbfyInqivoWorkflowExecution WHERE id = @0", workflow.ExecutionId))!.WorkflowVersionId);
        Assert.Equal(1, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowOutbox WHERE executionId = @0", workflow.ExecutionId));
        Assert.Equal(1, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowStep WHERE executionId = @0", workflow.ExecutionId));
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
    public void WorkflowPersistence_PinsSnapshots_AndEnforcesExecutionQueueAndStepIdentity()
    {
        InqivoFormDto form = NewForm();
        InqivoFormVersionDto publication = NewVersion(form.Id);
        Insert(form);
        Insert(publication);
        InqivoSubmissionDto submission = NewSubmission(form, publication);
        Insert(submission);
        var snapshot = NewWorkflowVersion(form.Id, publication.Id);
        Insert(snapshot);
        var next = NewWorkflowVersion(form.Id, publication.Id);
        next.VersionNumber = 2;
        next.DefinitionJson = "{\"actions\":[]}";
        Insert(next);
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(NewWorkflowVersion(form.Id, publication.Id))), unique: true);
        var orphanVersion = NewWorkflowVersion(form.Id, Guid.NewGuid());
        orphanVersion.VersionNumber = 3;
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(orphanVersion)), unique: false);

        var (executionId, queueId, actionId) = InsertWorkflowRecords(submission.Id, snapshot.Id);
        var duplicate = new InqivoWorkflowExecutionDto
        {
            Id = Guid.NewGuid(), SubmissionId = submission.Id, WorkflowVersionId = next.Id,
            CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow,
        };
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(duplicate)), unique: true);
        duplicate.SubmissionId = Guid.NewGuid();
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(duplicate)), unique: false);
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(new InqivoWorkflowOutboxDto
        {
            Id = Guid.NewGuid(), ExecutionId = executionId, AvailableUtc = DateTime.UtcNow,
        })), unique: true);
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(new InqivoWorkflowOutboxDto
        {
            Id = Guid.NewGuid(), ExecutionId = Guid.NewGuid(), AvailableUtc = DateTime.UtcNow,
        })), unique: false);
        var repeated = new InqivoWorkflowStepDto
        {
            Id = Guid.NewGuid(), ExecutionId = executionId, ActionId = actionId, StepNumber = 2, UpdatedUtc = DateTime.UtcNow,
        };
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(repeated)), unique: true);
        repeated.ActionId = Guid.NewGuid();
        repeated.StepNumber = 1;
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(repeated)), unique: true);
        repeated.ExecutionId = Guid.NewGuid();
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(repeated)), unique: false);

        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        var retained = Assert.Single(scope.Database.Fetch<InqivoWorkflowVersionDto>(
            new Sql("SELECT * FROM umbfyInqivoWorkflowVersion WHERE id = @0", snapshot.Id)));
        Assert.Equal((snapshot.FormId, snapshot.FormVersionId, 1, snapshot.DefinitionJson),
            (retained.FormId, retained.FormVersionId, retained.VersionNumber, retained.DefinitionJson));
        var execution = Assert.Single(scope.Database.Fetch<InqivoWorkflowExecutionDto>(
            new Sql("SELECT * FROM umbfyInqivoWorkflowExecution WHERE id = @0", executionId)));
        Assert.Equal(snapshot.Id, execution.WorkflowVersionId);
        Assert.Null(execution.CompletedUtc);
        var queued = Assert.Single(scope.Database.Fetch<InqivoWorkflowOutboxDto>(
            new Sql("SELECT * FROM umbfyInqivoWorkflowOutbox WHERE id = @0", queueId)));
        Assert.Null(queued.LeaseToken);
        Assert.Null(queued.LeaseExpiresUtc);
    }

    [Fact]
    public void WorkflowOutbox_SupportsDueClaimExpiryAndStaleTokenFencing()
    {
        var form = NewForm();
        var publication = NewVersion(form.Id);
        Insert(form);
        Insert(publication);
        var submission = NewSubmission(form, publication);
        Insert(submission);
        var snapshot = NewWorkflowVersion(form.Id, publication.Id);
        Insert(snapshot);
        var (_, queueId, _) = InsertWorkflowRecords(submission.Id, snapshot.Id);
        var now = new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        Guid first = Guid.NewGuid(), second = Guid.NewGuid();
        // SQL shape/capability check only; this does not run or register a worker.
        const string claim = "UPDATE umbfyInqivoWorkflowOutbox SET leaseToken = @0, leaseExpiresUtc = @1 WHERE id = @2 AND availableUtc <= @3 AND (leaseExpiresUtc IS NULL OR leaseExpiresUtc <= @3)";
        const string finish = "DELETE FROM umbfyInqivoWorkflowOutbox WHERE id = @0 AND leaseToken = @1 AND leaseExpiresUtc > @2";
        using IScope scope = host.Get<IScopeProvider>().CreateScope();
        scope.Database.Execute("UPDATE umbfyInqivoWorkflowOutbox SET availableUtc = @0 WHERE id = @1", now, queueId);
        Assert.Equal(0, scope.Database.Execute(claim, first, now.AddMinutes(1), queueId, now.AddSeconds(-1)));
        Assert.Equal(1, scope.Database.Execute(claim, first, now.AddMinutes(1), queueId, now));
        Assert.Equal(0, scope.Database.Execute(claim, second, now.AddMinutes(2), queueId, now.AddSeconds(1)));
        Assert.Equal(0, scope.Database.Execute(finish, queueId, first, now.AddMinutes(1)));
        Assert.Equal(1, scope.Database.Execute(claim, second, now.AddMinutes(2), queueId, now.AddMinutes(1)));
        Assert.Equal(0, scope.Database.Execute(finish, queueId, first, now.AddMinutes(1)));
        Assert.Equal(1, scope.Database.Execute(finish, queueId, second, now.AddMinutes(1)));
        scope.Complete();
    }

    [Fact]
    public void WorkflowPersistence_IncompleteScopeRollsBackSyntheticSubmissionAndQueue()
    {
        var form = NewForm();
        var publication = NewVersion(form.Id);
        Insert(form);
        Insert(publication);
        var snapshot = NewWorkflowVersion(form.Id, publication.Id);
        Insert(snapshot);
        var submission = NewSubmission(form, publication);
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Insert(submission);
            var execution = NewWorkflowExecution(submission.Id, snapshot.Id);
            scope.Database.Insert(execution);
            scope.Database.Insert(new InqivoWorkflowOutboxDto
            {
                Id = Guid.NewGuid(), ExecutionId = execution.Id, AvailableUtc = DateTime.UtcNow,
            });
            // An uncompleted transaction must not expose submission or queued work.
        }
        using IScope read = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(0, read.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoSubmission WHERE id = @0", submission.Id));
        Assert.Equal(0, read.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowExecution WHERE submissionId = @0", submission.Id));
        Assert.Equal(0, read.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowOutbox WHERE executionId NOT IN (SELECT id FROM umbfyInqivoWorkflowExecution)"));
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

    [Fact]
    public void FormLifecycle_IsScoped_AndPublishedVersionsRemainUnchanged()
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
        FormSiteAccess access = NewAccess();
        FormSiteAccess other = NewAccess();
        FormDefinition initial = Assert.IsType<FormDefinition>(FormTemplates.Create("contact"));
        FormDraft created = Success(store.Create(access, "Contact", initial));
        Guid id = created.Summary.Id;
        Assert.Equal(1, created.Summary.Revision);
        Assert.Null(created.Summary.PublishedVersionNumber);
        Assert.Equal(FormOperationStatus.NotFound, store.GetDraft(other, id).Status);
        Assert.Empty(store.List(other, 1, 10).Items);
        Assert.Equal(FormOperationStatus.NotFound, store.SaveDraft(other, id, 1, "Foreign", initial).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.Publish(other, id, 1).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.Archive(other, id, 1).Status);

        FormDraft published = Success(store.Publish(access, id, 1));
        Assert.Equal(2, published.Summary.Revision);
        Assert.Equal(1, published.Summary.PublishedVersionNumber);
        FormVersion first = Success(store.GetVersion(access, id, 1));

        FormDefinition renamed = initial with
        {
            Fields = [initial.Fields[2], initial.Fields[0] with { Label = "Full name" }, initial.Fields[1]],
        };
        FormDraft draft = Success(store.SaveDraft(access, id, 2, "Contact updated", renamed));
        Assert.Equal(3, draft.Summary.Revision);
        Assert.Equal(1, draft.Summary.PublishedVersionNumber);
        Assert.Equal(FormOperationStatus.Conflict, store.SaveDraft(access, id, 2, "Stale", initial).Status);
        Assert.Equal(FormOperationStatus.Conflict, store.Publish(access, id, 2).Status);

        FormDraft secondPublished = Success(store.Publish(access, id, 3));
        Assert.Equal(2, secondPublished.Summary.PublishedVersionNumber);
        Assert.Equal(4, secondPublished.Summary.Revision);
        Assert.Equal("Contact", Success(store.GetVersion(access, id, 1)).Summary.DisplayName);
        Assert.Equal(first.Definition.Fields.Select(f => f.Label), Success(store.GetVersion(access, id, 1)).Definition.Fields.Select(f => f.Label));
        FormVersion second = Success(store.GetVersion(access, id, 2));
        Assert.Equal(renamed.Fields.Select(f => f.Id), second.Definition.Fields.Select(f => f.Id));
        Assert.Equal(access.ActorKey, second.Summary.PublishedBy);
        Assert.Equal(new[] { 2, 1 }, store.ListVersions(access, id, 1, 10).Items.Select(v => v.Number));
        Assert.Equal(FormOperationStatus.NotFound, store.GetVersion(other, id, 1).Status);
        Assert.Empty(store.ListVersions(other, id, 1, 10).Items);
        Assert.Single(store.List(access, 1, 10).Items);

        FormDraft archived = Success(store.Archive(access, id, 4));
        Assert.NotNull(archived.Summary.ArchivedUtc);
        Assert.Equal(5, archived.Summary.Revision);
        Assert.Equal(FormOperationStatus.Archived, store.SaveDraft(access, id, 5, "No", initial).Status);
        Assert.Equal(FormOperationStatus.Archived, store.Publish(access, id, 5).Status);
        Assert.Equal(FormOperationStatus.Archived, store.Archive(access, id, 5).Status);
        Assert.Equal(2, store.ListVersions(access, id, 1, 10).Total);
        Assert.Equal("Contact", Success(store.GetVersion(access, id, 1)).Summary.DisplayName);
    }

    [Fact]
    public async Task ConcurrentPublishers_OnlyOneCanAdvanceTheSameDraft()
    {
        FormSiteAccess access = NewAccess();
        Guid id;
        using (IServiceScope services = host.Services.CreateScope())
        {
            IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
            id = Success(store.Create(access, "Concurrent", FormTemplates.Create("contact")!)).Summary.Id;
        }

        using var start = new Barrier(2);
        Task<FormResult<FormDraft>> PublishAsync() => Task.Run(() =>
        {
            using IServiceScope services = host.Services.CreateScope();
            IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return store.Publish(access, id, 1);
        });

        FormResult<FormDraft>[] results = await Task.WhenAll(PublishAsync(), PublishAsync());
        Assert.Single(results, result => result.Status == FormOperationStatus.Success);
        Assert.Single(results, result => result.Status == FormOperationStatus.Conflict);
        using IServiceScope after = host.Services.CreateScope();
        IFormStore final = after.ServiceProvider.GetRequiredService<IFormStore>();
        FormDraft draft = Success(final.GetDraft(access, id));
        Assert.Equal(2, draft.Summary.Revision);
        Assert.Equal(1, draft.Summary.PublishedVersionNumber);
        Assert.Single(final.ListVersions(access, id, 1, 10).Items);
    }

    [Fact]
    public void InvalidDraftAndCorruptPublicationPointer_DoNotWriteHistory()
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
        FormSiteAccess access = NewAccess();
        Guid blank = Success(store.Create(access, "Blank", FormDefinition.Empty())).Summary.Id;
        Assert.Equal(FormOperationStatus.Invalid, store.Publish(access, blank, 1).Status);
        Assert.Equal(0, store.ListVersions(access, blank, 1, 10).Total);
        Assert.Equal(1, Success(store.GetDraft(access, blank)).Summary.Revision);

        FormDefinition definition = FormTemplates.Create("contact")!;
        Guid id = Success(store.Create(access, "Bad pointer", definition)).Summary.Id;
        // Simulate an invalid pointer left by an out-of-band database change.
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute("UPDATE umbfyInqivoForm SET publishedVersionNumber = 7 WHERE id = @0", id);
            scope.Complete();
        }
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, store.Publish(access, id, 1).Status);
        FormDraft after = Success(store.GetDraft(access, id));
        Assert.Equal(7, after.Summary.PublishedVersionNumber);
        Assert.Equal(1, after.Summary.Revision);
        Assert.Empty(store.ListVersions(access, id, 1, 10).Items);

        FormDefinition changedKind = definition with
        {
            Fields = [definition.Fields[0] with { Kind = FormFieldKind.Number }, definition.Fields[1], definition.Fields[2]],
        };
        Assert.Equal(FormOperationStatus.Invalid, store.SaveDraft(access, id, 1, "Changed", changedKind).Status);
    }

    [Fact]
    public void UnknownSchemaVersionCannotBeReadOrOverwritten()
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
        FormSiteAccess access = NewAccess();
        FormDefinition definition = FormTemplates.Create("contact")!;
        Guid id = Success(store.Create(access, "Future format", definition)).Summary.Id;
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute("UPDATE umbfyInqivoForm SET draftSchemaVersion = 999 WHERE id = @0", id);
            scope.Complete();
        }
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, store.GetDraft(access, id).Status);
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, store.SaveDraft(access, id, 1, "No overwrite", definition).Status);
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, store.Publish(access, id, 1).Status);
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, store.Archive(access, id, 1).Status);
        Assert.Equal(1, Assert.Single(store.List(access, 1, 10).Items).Revision);
        Assert.Empty(store.ListVersions(access, id, 1, 10).Items);
    }

    [Fact]
    public async Task ApplicationResolvesScopeForEveryOperation_AndNeverUsesAnUntrustedActor()
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
        FormSiteAccess access = NewAccess();
        var resolver = new TestResolver(access);
        var application = new FormService(resolver, store);
        Guid root = access.SiteRootKey;

        FormDraft created = Success(await application.CreateAsync(root, "Scoped", "contact"));
        Guid id = created.Summary.Id;
        _ = Success(await application.PublishAsync(root, id, 1));
        Assert.Equal(access.ActorKey, Success(await application.GetVersionAsync(root, id, 1)).Summary.PublishedBy);

        // Revocation on the same service instance cannot leave cached authorization.
        resolver.Access = null;
        Assert.Equal(FormOperationStatus.Forbidden, (await application.ListAsync(root, 1, 10)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.GetDraftAsync(root, id)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.CreateAsync(root, "Denied", "contact")).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.SaveDraftAsync(root, id, 2, "Denied", created.Definition)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.PublishAsync(root, id, 2)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.ArchiveAsync(root, id, 2)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.ListVersionsAsync(root, id, 1, 10)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await application.GetVersionAsync(root, id, 1)).Status);
        Assert.Single(store.List(access, 1, 10).Items);
        Assert.Equal(2, Success(store.GetDraft(access, id)).Summary.Revision);
        Assert.Single(store.ListVersions(access, id, 1, 10).Items);

        resolver.Access = access;
        Assert.Equal(FormOperationStatus.Forbidden, (await application.GetDraftAsync(Guid.NewGuid(), id)).Status);
    }

    [Fact]
    public async Task ActualNativeScope_RequiresAuthenticationSectionAndRootBrowse()
    {
        IShortStringHelper strings = host.Get<IShortStringHelper>();
        string alias = "inqivoRoot" + Guid.NewGuid().ToString("N");
        var type = new ContentType(strings, Constants.System.Root)
        {
            Key = Guid.NewGuid(), Alias = alias, Name = "Inqivo test root", AllowedAsRoot = true,
        };
        var typeCreated = await host.Get<IContentTypeService>().CreateAsync(type, Constants.Security.SuperUserKey);
        Assert.True(typeCreated.Success, typeCreated.Result.ToString());

        IContentService content = host.Get<IContentService>();
        IContent rootA = content.Create("Site A", Constants.System.Root, alias);
        IContent rootB = content.Create("Site B", Constants.System.Root, alias);
        Assert.True(content.Save(rootA).Success);
        Assert.True(content.Save(rootB).Success);

        IUser allowed = await CreateEditorAsync(rootA.Id, hasSection: true, canBrowse: true);
        IUser deniedSection = await CreateEditorAsync(rootA.Id, hasSection: false, canBrowse: true);
        IUser deniedBrowse = await CreateEditorAsync(rootA.Id, hasSection: true, canBrowse: false);
        var accessor = new TestSecurityAccessor(allowed);
        var resolver = new FormSiteAccessResolver(accessor, host.Get<IEntityService>(), host.Get<AppCaches>(),
            host.Get<IContentPermissionService>());

        FormSiteAccess resolved = Assert.IsType<FormSiteAccess>(await resolver.ResolveAsync(rootA.Key));
        Assert.Equal(rootA.Key, resolved.SiteRootKey);
        Assert.Equal(allowed.Key, resolved.ActorKey);
        Assert.Null(await resolver.ResolveAsync(rootB.Key));
        Assert.Null(await resolver.ResolveAsync(Guid.Empty));
        Assert.Null(await resolver.ResolveAsync(Guid.NewGuid()));

        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [LeadAccessResolver.ViewGroupKeysPath + ":0"] = allowed.Groups.Single().Key.ToString(),
            [LeadAccessResolver.ViewGroupKeysPath + ":1"] = deniedBrowse.Groups.Single().Key.ToString(),
            [LeadAccessResolver.ViewGroupKeysPath + ":2"] = deniedSection.Groups.Single().Key.ToString(),
            [LeadAccessResolver.ManageGroupKeysPath + ":0"] = allowed.Groups.Single().Key.ToString(),
            [LeadAccessResolver.DeleteGroupKeysPath + ":0"] = allowed.Groups.Single().Key.ToString(),
            [WorkflowAccessResolver.ViewGroupKeysPath + ":0"] = allowed.Groups.Single().Key.ToString(),
            [WorkflowAccessResolver.ManageGroupKeysPath + ":0"] = allowed.Groups.Single().Key.ToString(),
            [WorkflowAccessResolver.ViewGroupKeysPath + ":1"] = deniedSection.Groups.Single().Key.ToString(),
            [WorkflowAccessResolver.ManageGroupKeysPath + ":1"] = deniedSection.Groups.Single().Key.ToString(),
            [WorkflowAccessResolver.ViewGroupKeysPath + ":2"] = deniedBrowse.Groups.Single().Key.ToString(),
            [WorkflowAccessResolver.ManageGroupKeysPath + ":2"] = deniedBrowse.Groups.Single().Key.ToString(),
            [WorkflowDiagnosticsAccessResolver.GroupKeysPath + ":0"] = allowed.Groups.Single().Key.ToString(),
            [WorkflowDiagnosticsAccessResolver.GroupKeysPath + ":1"] = deniedSection.Groups.Single().Key.ToString(),
            [WorkflowDiagnosticsAccessResolver.GroupKeysPath + ":2"] = deniedBrowse.Groups.Single().Key.ToString(),
        }).Build();
        var leadAccess = new LeadAccessResolver(accessor, configuration, resolver);
        Assert.Equal(resolved, await leadAccess.ResolveAsync(rootA.Key, LeadGrant.View, default));
        Assert.Equal(resolved, await leadAccess.ResolveAsync(rootA.Key, LeadGrant.Manage, default));
        Assert.Equal(resolved, await leadAccess.ResolveAsync(rootA.Key, LeadGrant.Delete, default));
        Assert.Null(await leadAccess.ResolveAsync(rootB.Key, LeadGrant.View, default));
        configuration[LeadAccessResolver.ManageGroupKeysPath + ":0"] = Guid.NewGuid().ToString();
        Assert.Null(await leadAccess.ResolveAsync(rootA.Key, LeadGrant.Manage, default));
        Assert.Equal(resolved, await leadAccess.ResolveAsync(rootA.Key, LeadGrant.Delete, default));
        configuration[LeadAccessResolver.ViewGroupKeysPath + ":0"] = "invalid";
        Assert.Null(await leadAccess.ResolveAsync(rootA.Key, LeadGrant.Delete, default));
        configuration[LeadAccessResolver.ViewGroupKeysPath + ":0"] = allowed.Groups.Single().Key.ToString();
        configuration[LeadAccessResolver.DeleteGroupKeysPath + ":0"] = Guid.NewGuid().ToString();
        Assert.Null(await leadAccess.ResolveAsync(rootA.Key, LeadGrant.Delete, default));
        var workflows = new WorkflowAccessResolver(accessor, configuration, resolver);
        var diagnostics = new WorkflowDiagnosticsAccessResolver(accessor, configuration, workflows);
        Assert.Equal(resolved, await diagnostics.ResolveAsync(rootA.Key, default));
        Assert.Null(await diagnostics.ResolveAsync(rootB.Key, default));
        configuration[WorkflowDiagnosticsAccessResolver.GroupKeysPath + ":0"] = Guid.NewGuid().ToString();
        Assert.Null(await diagnostics.ResolveAsync(rootA.Key, default));
        configuration[WorkflowDiagnosticsAccessResolver.GroupKeysPath + ":0"] = "invalid";
        Assert.Null(await diagnostics.ResolveAsync(rootA.Key, default));
        configuration[WorkflowDiagnosticsAccessResolver.GroupKeysPath + ":0"] = allowed.Groups.Single().Key.ToString();
        Assert.Equal(resolved, await workflows.ResolveViewAsync(rootA.Key, default));
        Assert.Equal(resolved, await workflows.ResolveManageAsync(rootA.Key, default));
        Assert.Null(await workflows.ResolveManageAsync(rootB.Key, default));
        configuration[WorkflowAccessResolver.ManageGroupKeysPath + ":0"] = Guid.NewGuid().ToString();
        Assert.Equal(resolved, await workflows.ResolveViewAsync(rootA.Key, default));
        Assert.Null(await workflows.ResolveManageAsync(rootA.Key, default));
        Assert.Equal(resolved, await diagnostics.ResolveAsync(rootA.Key, default));
        configuration[WorkflowAccessResolver.ManageGroupKeysPath + ":0"] = allowed.Groups.Single().Key.ToString();
        configuration[WorkflowAccessResolver.ViewGroupKeysPath + ":0"] = "not-a-group";
        Assert.Null(await diagnostics.ResolveAsync(rootA.Key, default));
        Assert.Null(await workflows.ResolveViewAsync(rootA.Key, default));
        Assert.Null(await workflows.ResolveManageAsync(rootA.Key, default));
        configuration[WorkflowAccessResolver.ViewGroupKeysPath + ":0"] = allowed.Groups.Single().Key.ToString();

        accessor.BackOfficeSecurity = new TestSecurity(deniedSection);
        Assert.Null(await leadAccess.ResolveAsync(rootA.Key, LeadGrant.View, default));
        Assert.Null(await diagnostics.ResolveAsync(rootA.Key, default));
        Assert.Null(await workflows.ResolveViewAsync(rootA.Key, default));
        Assert.Null(await workflows.ResolveManageAsync(rootA.Key, default));
        Assert.Null(await resolver.ResolveAsync(rootA.Key));
        accessor.BackOfficeSecurity = new TestSecurity(deniedBrowse);
        Assert.Null(await leadAccess.ResolveAsync(rootA.Key, LeadGrant.View, default));
        Assert.Null(await diagnostics.ResolveAsync(rootA.Key, default));
        Assert.Null(await workflows.ResolveViewAsync(rootA.Key, default));
        Assert.Null(await workflows.ResolveManageAsync(rootA.Key, default));
        Assert.Null(await resolver.ResolveAsync(rootA.Key));
        accessor.BackOfficeSecurity = new TestSecurity(null);
        Assert.Null(await resolver.ResolveAsync(rootA.Key));
    }


    [Fact]
    public async Task SubmissionAcceptance_IsScopedVersionedIdempotentAndConsentIsHistorical()
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore forms = services.ServiceProvider.GetRequiredService<IFormStore>();
        ISubmissionStore submissions = services.ServiceProvider.GetRequiredService<ISubmissionStore>();
        FormSiteAccess access = NewAccess();
        var site = new SubmissionSite(access.SiteRootKey);
        FormDefinition definition = SubmissionDefinition();
        FormDraft draft = Success(forms.Create(access, "Inquiry", definition));
        Guid formId = draft.Summary.Id;
        var attempt = new SubmissionAttempt(formId, Guid.NewGuid(), Guid.NewGuid(), SubmissionFields(definition));
        Assert.Equal(SubmissionStatus.Unavailable, submissions.Accept(site, attempt).Status);
        _ = Success(forms.Publish(access, formId, 1));
        FormVersion published = Success(forms.GetVersion(access, formId, 1));
        attempt = attempt with { FormVersionId = published.Summary.Id };

        // The submitted site is a trusted internal context, and every store query is scoped by it.
        Assert.Equal(SubmissionStatus.Unavailable, submissions.Accept(new(Guid.NewGuid()), attempt).Status);
        Assert.Equal(SubmissionStatus.StaleVersion, submissions.Accept(site, attempt with { FormVersionId = Guid.NewGuid() }).Status);
        Assert.Equal(SubmissionStatus.Invalid, submissions.Accept(site, attempt with { Fields = [] }).Status);
        Assert.Empty(ReadSubmissions(formId));

        FormDefinition edited = definition with
        {
            Fields = [definition.Fields[0] with { Label = "New label" },
                definition.Fields[1] with { Label = "New consent wording" }],
        };
        _ = Success(forms.SaveDraft(access, formId, 2, "Unpublished change", edited));
        SubmissionResult accepted = submissions.Accept(site, attempt);
        Assert.Equal(SubmissionStatus.Accepted, accepted.Status);
        SubmissionReceipt receipt = Assert.IsType<SubmissionReceipt>(accepted.Receipt);
        Assert.Equal(DateTimeKind.Utc, receipt.AcceptedUtc.Kind);
        Assert.Equal(3, Success(forms.GetDraft(access, formId)).Summary.Revision);

        SubmissionResult duplicate = submissions.Accept(site, attempt with { Fields = SubmissionFields(definition, " Sample ").Reverse().ToArray() });
        Assert.Equal(SubmissionStatus.AlreadyAccepted, duplicate.Status);
        Assert.Equal(receipt, duplicate.Receipt);
        Assert.Equal(SubmissionStatus.IdempotencyConflict,
            submissions.Accept(site, attempt with { Fields = SubmissionFields(definition, "Different") }).Status);

        InqivoSubmissionDto row = Assert.Single(ReadSubmissions(formId));
        Assert.Equal((site.SiteRootKey, formId, published.Summary.Id, attempt.IdempotencyKey),
            (row.SiteRootKey, row.FormId, row.FormVersionId, row.IdempotencyKey));
        Assert.Equal(SubmissionValueValidator.SchemaVersion, row.ValuesSchemaVersion);
        Assert.Contains("Sample", row.ValuesJson, StringComparison.Ordinal);
        InqivoConsentDto consent = Assert.Single(ReadConsents(receipt.Id));
        Assert.Equal((definition.Fields[1].Id, true, definition.Fields[1].Label, definition.Fields[1].HelpText),
            (consent.FieldId, consent.Granted, consent.Label, consent.HelpText));

        _ = Success(forms.Publish(access, formId, 3));
        FormVersion latest = Success(forms.GetVersion(access, formId, 2));
        Assert.Equal(SubmissionStatus.StaleVersion, submissions.Accept(site, attempt).Status);
        Assert.Equal(SubmissionStatus.IdempotencyConflict,
            submissions.Accept(site, attempt with { FormVersionId = latest.Summary.Id }).Status);
        SubmissionResult next = submissions.Accept(site, attempt with { FormVersionId = latest.Summary.Id, IdempotencyKey = Guid.NewGuid() });
        Assert.Equal(SubmissionStatus.Accepted, next.Status);
        Assert.Equal("New consent wording", Assert.Single(ReadConsents(next.Receipt!.Id)).Label);
        _ = Success(forms.Archive(access, formId, 4));
        Assert.Equal(SubmissionStatus.Unavailable, submissions.Accept(site, attempt with { FormVersionId = latest.Summary.Id, IdempotencyKey = Guid.NewGuid() }).Status);
        Assert.Equal(2, ReadSubmissions(formId).Count);
        Assert.Equal(definition.Fields[1].Label, Assert.Single(ReadConsents(receipt.Id)).Label);

        // Read through the real provider after archive, retaining each immutable publication.
        var inbox = services.ServiceProvider.GetRequiredService<ISubmissionInboxStore>();
        var query = new InboxQuery(1, 1, formId, null, null);
        var firstPage = inbox.List(access, query);
        var secondPage = inbox.List(access, query with { Page = 2 });
        Assert.Equal(2, firstPage.Total);
        Assert.NotEqual(Assert.Single(firstPage.Items).Id, Assert.Single(secondPage.Items).Id);
        Assert.Empty(inbox.List(NewAccess(), query).Items);
        Assert.Empty(inbox.List(access, query with { FormId = Guid.NewGuid() }).Items);
        Assert.Empty(inbox.List(access, query with { Before = DateOnly.FromDateTime(receipt.AcceptedUtc) }).Items);
        Assert.Equal(2, inbox.List(access, query with { From = DateOnly.FromDateTime(receipt.AcceptedUtc) }).Total);
        var old = Success(inbox.Detail(access, receipt.Id));
        Assert.Equal("Inquiry", old.Summary.FormName);
        Assert.Equal(1, old.Summary.VersionNumber);
        Assert.Equal(definition.Fields[0].Label, old.Fields[0].Label);
        Assert.Equal("Sample", Assert.Single(old.Fields[0].Values));
        Assert.Equal(definition.Fields[1].Label, Assert.Single(old.Consents).Label);
        Assert.True(Assert.Single(old.Consents).Granted);
        Assert.Equal("New consent wording", Assert.Single(Success(inbox.Detail(access, next.Receipt!.Id)).Consents).Label);
        Assert.Equal(FormOperationStatus.NotFound, inbox.Detail(NewAccess(), receipt.Id).Status);
        var exportStore = services.ServiceProvider.GetRequiredService<ISubmissionExportStore>();
        var exportQuery = new SubmissionExportQuery(formId, null, null);
        Assert.Equal(2, exportStore.SelectForExport(access, exportQuery).Total);
        Assert.Empty(exportStore.SelectForExport(NewAccess(), exportQuery).Items);
        Assert.Empty(exportStore.SelectForExport(access, exportQuery with { FormId = Guid.NewGuid() }).Items);
        Assert.Empty(exportStore.SelectForExport(access, exportQuery with { Before = DateOnly.FromDateTime(receipt.AcceptedUtc) }).Items);
        var exporter = new SubmissionCsvExport(new TestExportResolver(access), exportStore);
        var export = await exporter.ExportAsync(access.SiteRootKey, exportQuery, default);
        Assert.Equal(SubmissionExportStatus.Success, export.Status);
        string csv = System.Text.Encoding.UTF8.GetString(Assert.IsType<byte[]>(export.Content));
        Assert.Contains("Original consent wording", csv);
        Assert.Contains("New consent wording", csv);
        Assert.Contains(receipt.Id.ToString("D"), csv);
        Assert.Contains(next.Receipt!.Id.ToString("D"), csv);
        using (IScope corrupt = host.Get<IScopeProvider>().CreateScope())
        {
            corrupt.Database.Execute("UPDATE umbfyInqivoConsent SET granted = @0 WHERE submissionId = @1", false, receipt.Id);
            corrupt.Complete();
        }
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, inbox.Detail(access, receipt.Id).Status);
        var corruptExport = await exporter.ExportAsync(access.SiteRootKey, exportQuery, default);
        Assert.Equal(SubmissionExportStatus.Unavailable, corruptExport.Status);
        Assert.Null(corruptExport.Content);
    }

    [Fact]
    public void CorruptOrForeignPublicationCannotBeAccepted()
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore forms = services.ServiceProvider.GetRequiredService<IFormStore>();
        ISubmissionStore submissions = services.ServiceProvider.GetRequiredService<ISubmissionStore>();
        FormSiteAccess access = NewAccess();
        FormDefinition definition = SubmissionDefinition();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, definition);
        SubmissionAttempt other = CreatePublishedAttempt(access, definition);
        Assert.Equal(SubmissionStatus.StaleVersion,
            submissions.Accept(new(access.SiteRootKey), attempt with { FormVersionId = other.FormVersionId }).Status);
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute("UPDATE umbfyInqivoFormVersion SET schemaVersion = 999 WHERE id = @0", attempt.FormVersionId);
            scope.Complete();
        }
        Assert.Equal(SubmissionStatus.InvalidStoredDefinition, submissions.Accept(new(access.SiteRootKey), attempt).Status);
        Assert.Empty(ReadSubmissions(attempt.FormId));
        Assert.Equal(2, Success(forms.GetDraft(access, attempt.FormId)).Summary.Revision);
    }

    [Fact]
    public void SubmissionConstraints_EnforceFormVersionAndConsentParentsAndUniqueKeys()
    {
        var first = NewForm();
        var second = NewForm();
        Insert(first);
        Insert(second);
        var version = NewVersion(first.Id);
        var secondVersion = NewVersion(second.Id);
        Insert(version);
        Insert(secondVersion);
        var accepted = NewSubmission(first, version);
        Insert(accepted);

        var duplicate = NewSubmission(first, version);
        duplicate.IdempotencyKey = accepted.IdempotencyKey;
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(duplicate)), unique: true);
        var independent = NewSubmission(second, secondVersion);
        independent.IdempotencyKey = accepted.IdempotencyKey;
        Insert(independent);

        var orphanVersion = NewSubmission(first, version);
        orphanVersion.FormVersionId = Guid.NewGuid();
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(orphanVersion)), unique: false);
        var orphanForm = NewSubmission(first, version);
        orphanForm.FormId = Guid.NewGuid();
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(orphanForm)), unique: false);

        var consent = new InqivoConsentDto
        {
            Id = Guid.NewGuid(), SubmissionId = accepted.Id, FieldId = Guid.NewGuid(), Granted = false, Label = "Consent",
        };
        Insert(consent);
        var repeated = new InqivoConsentDto
        {
            Id = Guid.NewGuid(), SubmissionId = accepted.Id, FieldId = consent.FieldId, Label = "Consent",
        };
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(repeated)), unique: true);
        repeated.SubmissionId = Guid.NewGuid();
        AssertConstraint(Assert.ThrowsAny<Exception>(() => Insert(repeated)), unique: false);
    }

    [Fact]
    public async Task ConcurrentSubmissionsWithSameKey_ReturnOneReceiptAndOneConsentRecord()
    {
        FormSiteAccess access = NewAccess();
        FormDefinition definition = SubmissionDefinition();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, definition);
        using var start = new Barrier(2);
        Task<SubmissionResult> SubmitAsync() => Task.Run(() =>
        {
            using IServiceScope services = host.Services.CreateScope();
            ISubmissionStore store = services.ServiceProvider.GetRequiredService<ISubmissionStore>();
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return store.Accept(new(access.SiteRootKey), attempt);
        });

        SubmissionResult[] results = await Task.WhenAll(SubmitAsync(), SubmitAsync());
        Assert.Single(results, r => r.Status == SubmissionStatus.Accepted);
        Assert.Single(results, r => r.Status == SubmissionStatus.AlreadyAccepted);
        Assert.Equal(results[0].Receipt, results[1].Receipt);
        Assert.Single(ReadSubmissions(attempt.FormId));
        Assert.Single(ReadConsents(results[0].Receipt!.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AcceptanceSerializesWithPublicationOrArchive(bool archive)
    {
        FormSiteAccess access = NewAccess();
        FormDefinition definition = SubmissionDefinition();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, definition);
        using var start = new Barrier(2);
        Task<SubmissionResult> submission = Task.Run(() =>
        {
            using IServiceScope services = host.Services.CreateScope();
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return services.ServiceProvider.GetRequiredService<ISubmissionStore>().Accept(new(access.SiteRootKey), attempt);
        });
        Task<FormResult<FormDraft>> change = Task.Run(() =>
        {
            using IServiceScope services = host.Services.CreateScope();
            IFormStore store = services.ServiceProvider.GetRequiredService<IFormStore>();
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return archive ? store.Archive(access, attempt.FormId, 2) : store.Publish(access, attempt.FormId, 2);
        });

        await Task.WhenAll(submission, change);
        FormDraft updated = Success(await change);
        Assert.Equal(3, updated.Summary.Revision);
        SubmissionResult result = await submission;
        if (result.Status == SubmissionStatus.Accepted)
        {
            InqivoSubmissionDto row = Assert.Single(ReadSubmissions(attempt.FormId));
            Assert.Equal(attempt.FormVersionId, row.FormVersionId);
            Assert.Single(ReadConsents(row.Id));
        }
        else
        {
            Assert.Equal(archive ? SubmissionStatus.Unavailable : SubmissionStatus.StaleVersion, result.Status);
            Assert.Empty(ReadSubmissions(attempt.FormId));
        }
    }

    [Fact]
    public void FailedConsentInsert_RollsBackSubmissionAndPermitsRetry()
    {
        FormSiteAccess access = NewAccess();
        FormDefinition definition = SubmissionDefinition();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, definition);
        // Trigger only in the disposable provider test; forces a real failure after the parent insert.
        const string trigger = "inqivo_test_fail_consent";
        using (IScope setup = host.Get<IScopeProvider>().CreateScope())
        {
            string sql = host.UsesSqlServer
                ? $"CREATE TRIGGER {trigger} ON umbfyInqivoConsent AFTER INSERT AS BEGIN THROW 51000, 'Synthetic consent failure', 1; END"
                : $"CREATE TRIGGER {trigger} BEFORE INSERT ON umbfyInqivoConsent BEGIN SELECT RAISE(ABORT, 'Synthetic consent failure'); END";
            setup.Database.Execute(sql);
            setup.Complete();
        }

        try
        {
            using IServiceScope services = host.Services.CreateScope();
            ISubmissionStore store = services.ServiceProvider.GetRequiredService<ISubmissionStore>();
            Assert.ThrowsAny<Exception>(() => store.Accept(new(access.SiteRootKey), attempt));
            Assert.Empty(ReadSubmissions(attempt.FormId));
        }
        finally
        {
            using IScope cleanup = host.Get<IScopeProvider>().CreateScope();
            cleanup.Database.Execute($"DROP TRIGGER {trigger}");
            cleanup.Complete();
        }

        using IServiceScope retryServices = host.Services.CreateScope();
        SubmissionResult retry = retryServices.ServiceProvider.GetRequiredService<ISubmissionStore>().Accept(new(access.SiteRootKey), attempt);
        Assert.Equal(SubmissionStatus.Accepted, retry.Status);
        Assert.Single(ReadSubmissions(attempt.FormId));
        Assert.Single(ReadConsents(retry.Receipt!.Id));
    }

    [Fact]
    public void Erasure_IsScopedAtomicAndRejectsReplay_WithoutRemovingFormsOrOtherSubmissions()
    {
        FormSiteAccess access = NewAccess();
        FormDefinition definition = SubmissionDefinition();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, definition);
        using IServiceScope services = host.Services.CreateScope();
        var accepts = services.ServiceProvider.GetRequiredService<ISubmissionStore>();
        var erases = services.ServiceProvider.GetRequiredService<ISubmissionErasureStore>();
        var forms = services.ServiceProvider.GetRequiredService<IFormStore>();
        var site = new SubmissionSite(access.SiteRootKey);
        var receipt = Assert.IsType<SubmissionReceipt>(accepts.Accept(site, attempt).Receipt);
        var secondAttempt = attempt with { IdempotencyKey = Guid.NewGuid() };
        var second = Assert.IsType<SubmissionReceipt>(accepts.Accept(site, secondAttempt).Receipt);
        var original = Success(forms.GetDraft(access, attempt.FormId));
        // Historical receipts accepted without configuration are never backfilled.
        AssertNoWorkflowExecution(receipt.Id);
        AssertNoWorkflowExecution(second.Id);
        var snapshot = NewWorkflowVersion(attempt.FormId, attempt.FormVersionId);
        Insert(snapshot);
        var firstWorkflow = InsertWorkflowRecords(receipt.Id, snapshot.Id);
        var secondWorkflow = InsertWorkflowRecords(second.Id, snapshot.Id);
        Assert.Equal(FormOperationStatus.NotFound, erases.Erase(NewAccess(), attempt.FormId, receipt.Id));
        Assert.Equal(FormOperationStatus.NotFound, erases.Erase(access, Guid.NewGuid(), receipt.Id));
        Assert.Equal(2, ReadSubmissions(attempt.FormId).Count);
        Assert.Empty(erases.History(access, 1, 20).Items);
        AssertWorkflowRecords(firstWorkflow.ExecutionId, 1);
        AssertWorkflowRecords(secondWorkflow.ExecutionId, 1);
        Assert.Equal(FormOperationStatus.Success, erases.Erase(access, attempt.FormId, receipt.Id));
        AssertWorkflowRecords(firstWorkflow.ExecutionId, 0);
        AssertWorkflowRecords(secondWorkflow.ExecutionId, 1);
        AssertNoWorkflowExecution(receipt.Id);
        Assert.Empty(ReadConsents(receipt.Id));
        Assert.Equal(second.Id, Assert.Single(ReadSubmissions(attempt.FormId)).Id);
        Assert.Single(ReadConsents(second.Id));
        Assert.Equal(FormOperationStatus.NotFound, erases.Erase(access, attempt.FormId, receipt.Id));
        Assert.Equal(SubmissionStatus.IdempotencyConflict, accepts.Accept(site, attempt).Status);
        Assert.Equal(SubmissionStatus.IdempotencyConflict, accepts.Accept(site, attempt with { Fields = SubmissionFields(definition, "Different") }).Status);
        Assert.Equal(original.Summary.Revision, Success(forms.GetDraft(access, attempt.FormId)).Summary.Revision);
        Assert.Equal(attempt.FormVersionId, Success(forms.GetVersion(access, attempt.FormId, 1)).Summary.Id);

        var audit = Assert.Single(erases.History(access, 1, 20).Items);
        Assert.Equal(access.ActorKey, audit.ActorKey);
        Assert.NotEqual(receipt.Id, audit.Id);
        Assert.Equal(DateTimeKind.Utc, audit.DeletedUtc.Kind);
        Assert.Empty(erases.History(NewAccess(), 1, 20).Items);
        using (IScope auditScope = host.Get<IScopeProvider>().CreateScope(autoComplete: true))
        {
            var stored = Assert.Single(auditScope.Database.Fetch<InqivoSubmissionErasureDto>(
                new Sql("SELECT * FROM umbfyInqivoSubmissionErasure WHERE siteRootKey = @0", access.SiteRootKey)));
            Assert.Equal(64, stored.ReplayFingerprint.Length);
            Assert.DoesNotContain(attempt.IdempotencyKey.ToString("N"), stored.ReplayFingerprint, StringComparison.OrdinalIgnoreCase);
        }

        // Historical submissions may be erased after a form has been archived.
        _ = Success(forms.Archive(access, attempt.FormId, original.Summary.Revision));
        Assert.Equal(FormOperationStatus.Success, erases.Erase(access, attempt.FormId, second.Id));
        AssertWorkflowRecords(secondWorkflow.ExecutionId, 0);
        using (IScope preserved = host.Get<IScopeProvider>().CreateScope(autoComplete: true))
            Assert.Equal(1, preserved.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowVersion WHERE id = @0", snapshot.Id));
        Assert.Empty(ReadSubmissions(attempt.FormId));
        Assert.Empty(ReadConsents(second.Id));
        Assert.Equal(2, erases.History(access, 1, 20).Total);
    }

    [Fact]
    public void FailedErasureAuditInsert_RollsBackBothDeletesAndPermitsSafeRetry()
    {
        FormSiteAccess access = NewAccess();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, SubmissionDefinition());
        using IServiceScope services = host.Services.CreateScope();
        var accepts = services.ServiceProvider.GetRequiredService<ISubmissionStore>();
        var erases = services.ServiceProvider.GetRequiredService<ISubmissionErasureStore>();
        var receipt = Assert.IsType<SubmissionReceipt>(accepts.Accept(new(access.SiteRootKey), attempt).Receipt);
        var snapshot = NewWorkflowVersion(attempt.FormId, attempt.FormVersionId);
        Insert(snapshot);
        var workflow = InsertWorkflowRecords(receipt.Id, snapshot.Id);
        var leads = services.ServiceProvider.GetRequiredService<NPocoLeadStore>();
        var lead = Success(leads.CreateLead(access, "Independent opportunity"));
        Assert.Equal(FormOperationStatus.Success, leads.LinkSubmission(access, lead.Id, attempt.FormId, receipt.Id));
        const string trigger = "inqivo_test_fail_erasure_audit";
        using (IScope setup = host.Get<IScopeProvider>().CreateScope())
        {
            string sql = host.UsesSqlServer
                ? $"CREATE TRIGGER {trigger} ON umbfyInqivoSubmissionErasure AFTER INSERT AS BEGIN THROW 51000, 'Synthetic audit failure', 1; END"
                : $"CREATE TRIGGER {trigger} BEFORE INSERT ON umbfyInqivoSubmissionErasure BEGIN SELECT RAISE(ABORT, 'Synthetic audit failure'); END";
            setup.Database.Execute(sql);
            setup.Complete();
        }
        try
        {
            Assert.ThrowsAny<Exception>(() => erases.Erase(access, attempt.FormId, receipt.Id));
            Assert.Equal(receipt.Id, Assert.Single(ReadSubmissions(attempt.FormId)).Id);
            AssertWorkflowRecords(workflow.ExecutionId, 1);
            Assert.Equal(1, CountAssociations(receipt.Id));
            Assert.Single(ReadConsents(receipt.Id));
            Assert.Empty(erases.History(access, 1, 20).Items);
            Assert.Equal(SubmissionStatus.AlreadyAccepted, accepts.Accept(new(access.SiteRootKey), attempt).Status);
        }
        finally
        {
            using IScope cleanup = host.Get<IScopeProvider>().CreateScope();
            cleanup.Database.Execute($"DROP TRIGGER {trigger}");
            cleanup.Complete();
        }
        Assert.Equal(FormOperationStatus.Success, erases.Erase(access, attempt.FormId, receipt.Id));
        AssertWorkflowRecords(workflow.ExecutionId, 0);
        Assert.Equal(0, CountAssociations(receipt.Id));
        Assert.Single(leads.History(access, lead.Id, 1, 20).Items);
        Assert.Empty(ReadSubmissions(attempt.FormId));
        Assert.Empty(ReadConsents(receipt.Id));
        Assert.Single(erases.History(access, 1, 20).Items);
    }

    [Fact]
    public async Task ConcurrentErasureAndReplay_CannotRecreateSubmissionOrDuplicateAudit()
    {
        FormSiteAccess access = NewAccess();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, SubmissionDefinition());
        var site = new SubmissionSite(access.SiteRootKey);
        Guid id;
        using (IServiceScope services = host.Services.CreateScope())
        {
            id = Assert.IsType<SubmissionReceipt>(
                services.ServiceProvider.GetRequiredService<ISubmissionStore>().Accept(site, attempt).Receipt).Id;
        }

        using var start = new Barrier(3);
        Task<FormOperationStatus> Erase() => Task.Run(() =>
        {
            using IServiceScope services = host.Services.CreateScope();
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return services.ServiceProvider.GetRequiredService<ISubmissionErasureStore>().Erase(access, attempt.FormId, id);
        });
        Task<FormOperationStatus> first = Erase(), second = Erase();
        Task<SubmissionResult> replay = Task.Run(() =>
        {
            using IServiceScope services = host.Services.CreateScope();
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return services.ServiceProvider.GetRequiredService<ISubmissionStore>().Accept(site, attempt);
        });
        await Task.WhenAll(first, second, replay);
        Assert.Contains((await replay).Status, new[] { SubmissionStatus.AlreadyAccepted, SubmissionStatus.IdempotencyConflict });
        Assert.Contains(FormOperationStatus.Success, new[] { await first, await second });
        Assert.Contains(FormOperationStatus.NotFound, new[] { await first, await second });
        Assert.Empty(ReadSubmissions(attempt.FormId));
        Assert.Empty(ReadConsents(id));
        using IServiceScope check = host.Services.CreateScope();
        Assert.Single(check.ServiceProvider.GetRequiredService<ISubmissionErasureStore>().History(access, 1, 20).Items);
    }

    [Fact]
    public async Task Picker_RequiresNativeContentEditorAccess_WithoutInqivoManagementPermission()
    {
        IShortStringHelper strings = host.Get<IShortStringHelper>();
        string alias = "inqivoPicker" + Guid.NewGuid().ToString("N");
        var type = new ContentType(strings, Constants.System.Root)
        {
            Key = Guid.NewGuid(), Alias = alias, Name = "Picker site", AllowedAsRoot = true,
        };
        var typeCreated = await host.Get<IContentTypeService>().CreateAsync(type, Constants.Security.SuperUserKey);
        Assert.True(typeCreated.Success, typeCreated.Result.ToString());
        IContentService content = host.Get<IContentService>();
        IContent root = content.Create("Picker Site A", Constants.System.Root, alias);
        IContent foreign = content.Create("Picker Site B", Constants.System.Root, alias);
        Assert.True(content.Save(root).Success);
        Assert.True(content.Save(foreign).Success);
        IContent page = content.Create("Page", root.Id, alias);
        Assert.True(content.Save(page).Success);

        IUser editor = await CreateEditorAsync(root.Id, hasSection: false, canBrowse: true, canUpdate: true, canCreate: true);
        IUser readOnly = await CreateEditorAsync(root.Id, hasSection: false, canBrowse: true);
        IUser subtreeEditor = await CreateEditorAsync(page.Id, hasSection: false, canBrowse: true, canUpdate: true, canCreate: true);
        IUser inqivoOnly = await CreateEditorAsync(root.Id, hasSection: true, canBrowse: true, canUpdate: true, hasContentSection: false);
        var accessor = new TestSecurityAccessor(editor);
        var resolver = new FormPickerAccessResolver(accessor, content, host.Get<IEntityService>(), host.Get<AppCaches>(),
            host.Get<IContentPermissionService>());
        var existing = new FormPickerContext(page.Key, null);
        var create = new FormPickerContext(null, root.Key);
        FormSiteAccess access = Assert.IsType<FormSiteAccess>(await resolver.ResolveAsync(existing));
        Assert.Equal(root.Key, access.SiteRootKey);
        Assert.Equal(editor.Key, access.ActorKey);
        Assert.Equal(access, await resolver.ResolveAsync(create));
        Assert.Null(await resolver.ResolveAsync(new(foreign.Key, null)));
        Assert.Null(await resolver.ResolveAsync(new(null, foreign.Key)));
        Assert.Null(await resolver.ResolveAsync(new(page.Key, root.Key)));
        Assert.Null(await resolver.ResolveAsync(new(null, null)));
        Assert.Null(await resolver.ResolveAsync(new(Guid.NewGuid(), null)));

        var formAccess = new FormSiteAccessResolver(accessor, host.Get<IEntityService>(), host.Get<AppCaches>(),
            host.Get<IContentPermissionService>());
        Assert.Null(await formAccess.ResolveAsync(root.Key));
        accessor.BackOfficeSecurity = new TestSecurity(readOnly);
        Assert.Null(await resolver.ResolveAsync(existing));
        Assert.Null(await resolver.ResolveAsync(create));
        accessor.BackOfficeSecurity = new TestSecurity(subtreeEditor);
        Assert.Null(await resolver.ResolveAsync(existing));
        accessor.BackOfficeSecurity = new TestSecurity(inqivoOnly);
        Assert.Null(await resolver.ResolveAsync(existing));
        accessor.BackOfficeSecurity = null;
        Assert.Null(await resolver.ResolveAsync(existing));
    }

    [Fact]
    public void Picker_SearchAndResolveReturnOnlyValidCurrentPublishedNamesWithinTheResolvedSite()
    {
        FormSiteAccess access = NewAccess();
        FormSiteAccess foreign = NewAccess();
        FormDefinition definition = SubmissionDefinition();
        using IServiceScope services = host.Services.CreateScope();
        IFormStore forms = services.ServiceProvider.GetRequiredService<IFormStore>();
        var picker = services.ServiceProvider.GetRequiredService<NPocoFormPickerStore>();
        Guid id = Success(forms.Create(access, "Published 100%_Example", definition)).Summary.Id;
        Guid unpublished = Success(forms.Create(access, "Published draft only", definition)).Summary.Id;
        Guid other = Success(forms.Create(foreign, "Published foreign", definition)).Summary.Id;
        Guid archived = Success(forms.Create(access, "Published archived", definition)).Summary.Id;
        Guid corrupt = Success(forms.Create(access, "Published corrupt", definition)).Summary.Id;
        Assert.Null(picker.Resolve(access, id));
        foreach (var (scope, form) in new[] { (access, id), (foreign, other), (access, archived), (access, corrupt) })
            _ = Success(forms.Publish(scope, form, 1));
        _ = Success(forms.Archive(access, archived, 2));
        _ = Success(forms.SaveDraft(access, id, 2, "Unpublished rename", definition));
        using (IScope mutate = host.Get<IScopeProvider>().CreateScope())
        {
            mutate.Database.Execute("UPDATE umbfyInqivoFormVersion SET schemaVersion = 999 WHERE formId = @0", corrupt);
            mutate.Complete();
        }
        var result = picker.Search(access, 1, 20, "published");
        Assert.Equal(id, Assert.Single(result.Items).Id);
        Assert.False(result.HasMore);
        Assert.Equal("Published 100%_Example", picker.Resolve(access, id)!.DisplayName);
        Assert.Equal(id, Assert.Single(picker.Search(access, 1, 20, "%_").Items).Id);
        Assert.Empty(picker.Search(access, 1, 20, "Unpublished rename").Items);
        Assert.Null(picker.Resolve(access, unpublished));
        Assert.Null(picker.Resolve(access, other));
        Assert.Null(picker.Resolve(access, archived));
        Assert.Null(picker.Resolve(access, corrupt));
        Assert.Null(picker.Resolve(foreign, id));
        _ = Success(forms.Publish(access, id, 3));
        Assert.Equal("Unpublished rename", picker.Resolve(access, id)!.DisplayName);
        Assert.Empty(picker.Search(access, 1, 20, "100%_").Items);
        Assert.Equal(id, Assert.Single(picker.Search(access, 1, 20, "unpublished rename").Items).Id);
        Guid second = Success(forms.Create(access, "Z second", definition)).Summary.Id;
        _ = Success(forms.Publish(access, second, 1));
        var firstPage = picker.Search(access, 1, 1, "rename");
        Assert.Single(firstPage.Items);
        Assert.False(firstPage.HasMore);
        Guid pageableA = Success(forms.Create(access, "Pageable A", definition)).Summary.Id;
        Guid pageableB = Success(forms.Create(access, "Pageable B", definition)).Summary.Id;
        _ = Success(forms.Publish(access, pageableA, 1));
        _ = Success(forms.Publish(access, pageableB, 1));
        var bounded = picker.Search(access, 1, 1, "Pageable");
        Assert.True(bounded.HasMore);
        Assert.Equal(pageableA, Assert.Single(bounded.Items).Id);
        var last = picker.Search(access, 2, 1, "Pageable");
        Assert.False(last.HasMore);
        Assert.Equal(pageableB, Assert.Single(last.Items).Id);
        Assert.Throws<ArgumentException>(() => picker.Search(access, 1, 26, ""));
    }

    [Fact]
    public void PublicReaderExposesOnlyCurrentPublicationWithinTheResolvedSite()
    {
        FormSiteAccess access = NewAccess();
        FormDefinition definition = SubmissionDefinition();
        using IServiceScope services = host.Services.CreateScope();
        IFormStore forms = services.ServiceProvider.GetRequiredService<IFormStore>();
        IPublicFormReader reader = services.ServiceProvider.GetRequiredService<IPublicFormReader>();
        Guid id = Success(forms.Create(access, "Public contact", definition)).Summary.Id;
        var site = new SubmissionSite(access.SiteRootKey);
        Assert.Null(reader.Read(site, id));
        _ = Success(forms.Publish(access, id, 1));
        PublicFormPublication first = Assert.IsType<PublicFormPublication>(reader.Read(site, id));
        Assert.Equal("Public contact", first.DisplayName);
        Assert.Equal(Success(forms.GetVersion(access, id, 1)).Summary.Id, first.VersionId);
        Assert.Null(reader.Read(new(Guid.NewGuid()), id));

        _ = Success(forms.SaveDraft(access, id, 2, "Changed draft", definition with { SubmitLabel = "Send updated" }));
        Assert.Equal(first.VersionId, reader.Read(site, id)!.VersionId);
        Assert.Equal("Public contact", reader.Read(site, id)!.DisplayName);
        _ = Success(forms.Publish(access, id, 3));
        Assert.NotEqual(first.VersionId, reader.Read(site, id)!.VersionId);
        Assert.Equal("Send updated", reader.Read(site, id)!.Definition.SubmitLabel);
        _ = Success(forms.Archive(access, id, 4));
        Assert.Null(reader.Read(site, id));
    }

    [Fact]
    public void WorkflowConfiguration_IsStrictlyValidatedAgainstThePublishedFields()
    {
        FormDefinition form = SubmissionDefinition();
        var catalog = TestWorkflowCatalog();
        WorkflowDefinition valid = TestWorkflow(form);
        Assert.True(WorkflowDefinitionCodec.TryWrite(valid, form, catalog, out string json));
        Assert.True(WorkflowDefinitionCodec.TryRead(1, json, form, catalog, out WorkflowDefinition? read));
        Assert.Equal(valid.Actions.Select(action => action.Id), read!.Actions.Select(action => action.Id));
        Assert.False(WorkflowDefinitionCodec.TryRead(2, json, form, catalog, out _));
        Assert.False(WorkflowDefinitionCodec.TryRead(1, "{\"actions\":[],\"actions\":[]}", form, catalog, out _));
        Assert.False(WorkflowDefinitionCodec.TryRead(1, "{\"actions\":[],\"destination\":\"not-allowed\"}", form, catalog, out _));
        Assert.False(WorkflowDefinitionCodec.TryRead(1, "{\"actions\":[null]}", form, catalog, out _));
        Assert.False(WorkflowDefinitionCodec.TryRead(1, new string(' ', WorkflowDefinitionCodec.MaxUtf8Bytes + 1), form, catalog, out _));
        WorkflowAction action = valid.Actions[0];
        foreach (WorkflowDefinition invalid in new WorkflowDefinition[]
        {
            new([action, action]),
            new([action with { Id = Guid.Empty }]),
            new([action with { ProviderAlias = "unknown" }]),
            new([action with { Bindings = [] }]),
            new([action with { Bindings = [new("name", Guid.NewGuid())] }]),
            new([action with { Bindings = [new("name", form.Fields[1].Id)] }]),
            new([action with { Bindings = [new("other", form.Fields[0].Id)] }]),
            new([action with { Bindings = [action.Bindings[0], action.Bindings[0]] }]),
            new(Enumerable.Range(0, WorkflowDefinitionCodec.MaxActions + 1).Select(_ => action with { Id = Guid.NewGuid() }).ToArray()),
        })
            Assert.False(WorkflowDefinitionCodec.TryWrite(invalid, form, catalog, out _));

        Assert.False(WorkflowDefinitionCodec.TryWrite(valid, form, new WorkflowActionCatalog([]), out _));
        Assert.True(WorkflowDefinitionCodec.TryWrite(new([]), form, new WorkflowActionCatalog([]), out _));
        Assert.Throws<InvalidOperationException>(() => new WorkflowActionCatalog([new TestWorkflowProvider(), new TestWorkflowProvider()]));
    }

    [Fact]
    public void WorkflowConfiguration_IsScopedAppendOnlyAndNeverRebindsExistingReceipts()
    {
        FormSiteAccess access = NewAccess();
        FormDefinition form = SubmissionDefinition();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, form);
        var site = new SubmissionSite(access.SiteRootKey);
        var catalog = TestWorkflowCatalog();
        var configurations = new NPocoWorkflowConfigurationStore(host.Get<IScopeProvider>(), catalog);
        var accepts = new NPocoSubmissionStore(host.Get<IScopeProvider>(), catalog);
        WorkflowDefinition definition = TestWorkflow(form);

        var historical = Assert.IsType<SubmissionReceipt>(accepts.Accept(site, attempt).Receipt);
        AssertNoWorkflowExecution(historical.Id);
        Assert.Equal(FormOperationStatus.NotFound, configurations.Publish(NewAccess(), attempt.FormId, attempt.FormVersionId, 0, definition, FullWorkflowLicence).Status);
        Assert.Equal(FormOperationStatus.Conflict, configurations.Publish(access, attempt.FormId, Guid.NewGuid(), 0, definition, FullWorkflowLicence).Status);
        Assert.Equal(FormOperationStatus.Invalid, configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 0, new([definition.Actions[0] with { Bindings = [] }]), FullWorkflowLicence).Status);
        var first = Success(configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 0, definition, FullWorkflowLicence));
        Assert.Equal(1, first.VersionNumber);
        Assert.Equal(FormOperationStatus.Conflict, configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 0, definition, FullWorkflowLicence).Status);
        Assert.Equal(SubmissionStatus.AlreadyAccepted, accepts.Accept(site, attempt).Status);
        AssertNoWorkflowExecution(historical.Id);

        var queuedAttempt = attempt with { IdempotencyKey = Guid.NewGuid() };
        var queued = Assert.IsType<SubmissionReceipt>(accepts.Accept(site, queuedAttempt).Receipt);
        AssertQueuedWorkflow(queued, first.Id, definition);

        var reordered = new WorkflowDefinition(definition.Actions.Reverse().ToArray());
        var second = Success(configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 1, reordered, FullWorkflowLicence));
        Assert.Equal(2, second.VersionNumber);
        Assert.Equal(SubmissionStatus.AlreadyAccepted, accepts.Accept(site, queuedAttempt).Status);
        AssertQueuedWorkflow(queued, first.Id, definition);
        var next = Assert.IsType<SubmissionReceipt>(accepts.Accept(site, attempt with { IdempotencyKey = Guid.NewGuid() }).Receipt);
        AssertQueuedWorkflow(next, second.Id, reordered);

        _ = Success(configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 2, new([]), FullWorkflowLicence));
        var disabled = Assert.IsType<SubmissionReceipt>(accepts.Accept(site, attempt with { IdempotencyKey = Guid.NewGuid() }).Receipt);
        AssertNoWorkflowExecution(disabled.Id);

        _ = Success(configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 3, definition, FullWorkflowLicence));
        using IServiceScope services = host.Services.CreateScope();
        var forms = services.ServiceProvider.GetRequiredService<IFormStore>();
        Assert.Equal(2, Success(forms.GetDraft(access, attempt.FormId)).Summary.Revision);
        _ = Success(forms.Publish(access, attempt.FormId, 2));
        Guid publication = Success(forms.GetVersion(access, attempt.FormId, 2)).Summary.Id;
        Assert.Equal(FormOperationStatus.Conflict, configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 4, definition, FullWorkflowLicence).Status);
        var newerAttempt = attempt with { FormVersionId = publication, IdempotencyKey = Guid.NewGuid() };
        var notInherited = Assert.IsType<SubmissionReceipt>(accepts.Accept(site, newerAttempt).Receipt);
        AssertNoWorkflowExecution(notInherited.Id);
        var fifth = Success(configurations.Publish(access, attempt.FormId, publication, 4, definition, FullWorkflowLicence));
        var newer = Assert.IsType<SubmissionReceipt>(accepts.Accept(site, newerAttempt with { IdempotencyKey = Guid.NewGuid() }).Receipt);
        AssertQueuedWorkflow(newer, fifth.Id, definition);

        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        var versions = scope.Database.Fetch<InqivoWorkflowVersionDto>(new Sql(
            "SELECT * FROM umbfyInqivoWorkflowVersion WHERE formId = @0 ORDER BY versionNumber", attempt.FormId));
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, versions.Select(version => version.VersionNumber));
        Assert.All(versions, version => Assert.Equal(access.ActorKey, version.PublishedBy));
        Assert.Equal(first.Id, versions[0].Id);
        Assert.True(WorkflowDefinitionCodec.TryRead(versions[0].SchemaVersion, versions[0].DefinitionJson, form, catalog, out WorkflowDefinition? original));
        Assert.Equal(definition.Actions.Select(action => action.Id), original!.Actions.Select(action => action.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CorruptWorkflowConfiguration_FailsClosedWithoutAcceptingSubmission(bool foreignPublication)
    {
        FormSiteAccess access = NewAccess();
        FormDefinition form = SubmissionDefinition();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, form);
        SubmissionAttempt other = CreatePublishedAttempt(access, form);
        var catalog = TestWorkflowCatalog();
        var snapshot = NewWorkflowVersion(attempt.FormId, foreignPublication ? other.FormVersionId : attempt.FormVersionId);
        if (foreignPublication)
        {
            Assert.True(WorkflowDefinitionCodec.TryWrite(TestWorkflow(form), form, catalog, out string json));
            snapshot.DefinitionJson = json;
        }
        Insert(snapshot);

        var accepts = new NPocoSubmissionStore(host.Get<IScopeProvider>(), catalog);
        Assert.Equal(SubmissionStatus.InvalidStoredDefinition, accepts.Accept(new(access.SiteRootKey), attempt).Status);
        Assert.Empty(ReadSubmissions(attempt.FormId));
        Assert.Empty(ReadSubmissions(other.FormId));
    }

    [Fact]
    public async Task ConcurrentWorkflowAcceptance_CreatesExactlyOneExecutionAndOrderedSteps()
    {
        FormSiteAccess access = NewAccess();
        FormDefinition form = SubmissionDefinition();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, form);
        WorkflowDefinition definition = TestWorkflow(form);
        var catalog = TestWorkflowCatalog();
        var configurations = new NPocoWorkflowConfigurationStore(host.Get<IScopeProvider>(), catalog);
        var version = Success(configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 0, definition, FullWorkflowLicence));

        using var start = new Barrier(2);
        Task<SubmissionResult> SubmitAsync() => Task.Run(() =>
        {
            var accepts = new NPocoSubmissionStore(host.Get<IScopeProvider>(), catalog);
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return accepts.Accept(new(access.SiteRootKey), attempt);
        });
        SubmissionResult[] results = await Task.WhenAll(SubmitAsync(), SubmitAsync());
        Assert.Single(results, result => result.Status == SubmissionStatus.Accepted);
        Assert.Single(results, result => result.Status == SubmissionStatus.AlreadyAccepted);
        Assert.Equal(results[0].Receipt, results[1].Receipt);
        Assert.Single(ReadSubmissions(attempt.FormId));
        var receipt = Assert.IsType<SubmissionReceipt>(results[0].Receipt);
        Assert.Single(ReadConsents(receipt.Id));
        AssertQueuedWorkflow(receipt, version.Id, definition);
    }

    [Fact]
    public void FailedWorkflowOutboxInsert_RollsBackAcceptanceAndPermitsSafeRetryAndErasure()
    {
        FormSiteAccess access = NewAccess();
        FormDefinition form = SubmissionDefinition();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, form);
        WorkflowDefinition definition = TestWorkflow(form);
        var catalog = TestWorkflowCatalog();
        var configurations = new NPocoWorkflowConfigurationStore(host.Get<IScopeProvider>(), catalog);
        var version = Success(configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 0, definition, FullWorkflowLicence));
        var accepts = new NPocoSubmissionStore(host.Get<IScopeProvider>(), catalog);
        var site = new SubmissionSite(access.SiteRootKey);
        const string trigger = "inqivo_test_fail_workflow_outbox";
        using (IScope setup = host.Get<IScopeProvider>().CreateScope())
        {
            string sql = host.UsesSqlServer
                ? $"CREATE TRIGGER {trigger} ON umbfyInqivoWorkflowOutbox AFTER INSERT AS BEGIN THROW 51000, 'Synthetic outbox failure', 1; END"
                : $"CREATE TRIGGER {trigger} BEFORE INSERT ON umbfyInqivoWorkflowOutbox BEGIN SELECT RAISE(ABORT, 'Synthetic outbox failure'); END";
            setup.Database.Execute(sql);
            setup.Complete();
        }
        try
        {
            Assert.ThrowsAny<Exception>(() => accepts.Accept(site, attempt));
            Assert.Empty(ReadSubmissions(attempt.FormId));
            using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
            Assert.Equal(0, scope.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowExecution WHERE workflowVersionId = @0", version.Id));
        }
        finally
        {
            using IScope cleanup = host.Get<IScopeProvider>().CreateScope();
            cleanup.Database.Execute($"DROP TRIGGER {trigger}");
            cleanup.Complete();
        }
        var receipt = Assert.IsType<SubmissionReceipt>(accepts.Accept(site, attempt).Receipt);
        Guid executionId = AssertQueuedWorkflow(receipt, version.Id, definition);
        using IServiceScope services = host.Services.CreateScope();
        var erases = services.ServiceProvider.GetRequiredService<ISubmissionErasureStore>();
        Assert.Equal(FormOperationStatus.Success, erases.Erase(access, attempt.FormId, receipt.Id));
        AssertWorkflowRecords(executionId, 0);
        Assert.Empty(ReadConsents(receipt.Id));
        Assert.Empty(ReadSubmissions(attempt.FormId));
        Assert.Equal(SubmissionStatus.IdempotencyConflict, accepts.Accept(site, attempt).Status);
    }

    [Fact]
    public async Task WorkflowProcessor_RequiresLiveRootAndExecutableAction_AndKeepsMissingHandlersPending()
    {
        var type = new ContentType(host.Get<IShortStringHelper>(), Constants.System.Root)
        {
            Key = Guid.NewGuid(), Alias = "inqivoWorker" + Guid.NewGuid().ToString("N"),
            Name = "Inqivo worker root", AllowedAsRoot = true,
        };
        Assert.True((await host.Get<IContentTypeService>().CreateAsync(type, Constants.Security.SuperUserKey)).Success);
        IContentService content = host.Get<IContentService>();
        IContent root = content.Create("Worker site", Constants.System.Root, type.Alias);
        Assert.True(content.Save(root).Success);

        QueuedWorkflow queued = CreateQueuedWorkflow(root.Key);
        var engine = NewEngine(queued, new ManualWorkflowClock(queued.Receipt.AcceptedUtc));
        var runtime = host.Get<IRuntimeState>();
        var entities = host.Get<IEntityService>();
        var paid = new WorkerEntitlements(pro: true);
        var unavailable = new WorkflowProcessorCycle(runtime, entities, engine, new(queued.Catalog, []), paid);
        int page = 1;
        Assert.Equal(WorkflowProcessResult.NoWork, (await unavailable.RunOneAsync(root.Key, page, default)).Result);
        Assert.Equal(0, ReadWorkflowExecution(queued.ExecutionId).AttemptCount);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId)!.LeaseToken);

        var handler = new RecordingMetadataExecutor("test-action");
        var processor = new WorkflowProcessorCycle(runtime, entities, engine, new(queued.Catalog, [handler]), paid);
        Assert.Equal(WorkflowProcessResult.NoWork, (await processor.RunOneAsync(Guid.NewGuid(), page, default)).Result);
        Assert.Empty(handler.Calls);
        Assert.Equal(WorkflowProcessResult.Advanced, (await processor.RunOneAsync(root.Key, page, default)).Result);
        Assert.Single(handler.Calls);
        Assert.Equal(WorkflowProcessResult.Completed, (await processor.RunOneAsync(root.Key, page, default)).Result);
        Assert.Equal(2, handler.Calls.Count);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));
        Assert.Equal((int)WorkflowRunState.Succeeded, ReadWorkflowExecution(queued.ExecutionId).Status);

        using IServiceScope scope = host.Services.CreateScope();
        Assert.False(scope.ServiceProvider.GetRequiredService<WorkflowMetadataExecutors>().HasAny);
        Assert.Single(host.Services.GetServices<IHostedService>().OfType<WorkflowProcessorHostedService>());
    }

    [Fact]
    public void WorkflowProcessor_RestartsAtOldestPageAfterClaim()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var accepts = new NPocoSubmissionStore(host.Get<IScopeProvider>(), queued.Catalog);
        for (int i = 0; i < 32; i++)
        {
            SubmissionResult receipt = accepts.Accept(new(queued.Access.SiteRootKey),
                queued.Attempt with { IdempotencyKey = Guid.NewGuid() });
            Assert.Equal(SubmissionStatus.Accepted, receipt.Status);
        }

        var engine = new NPocoWorkflowExecutionEngine(host.Get<IScopeProvider>(), queued.Catalog,
            new ManualWorkflowClock(queued.Receipt.AcceptedUtc.AddMinutes(5)));
        int page = 1;
        Assert.NotNull(engine.ClaimNextAvailable(queued.Access.SiteRootKey, _ => true, ref page));
        Assert.Equal(1, page);
    }

    [Fact]
    public void WorkflowProcessor_RotatesBoundedCandidatePages_WithoutConsumingUnavailableAttempts()
    {
        QueuedWorkflow blocked = CreateQueuedWorkflow();
        var accepts = new NPocoSubmissionStore(host.Get<IScopeProvider>(), blocked.Catalog);
        for (int i = 0; i < 31; i++)
        {
            SubmissionResult receipt = accepts.Accept(new(blocked.Access.SiteRootKey),
                blocked.Attempt with { IdempotencyKey = Guid.NewGuid() });
            Assert.Equal(SubmissionStatus.Accepted, receipt.Status);
        }
        QueuedWorkflow runnable = CreateQueuedWorkflow(blocked.Access.SiteRootKey, "alternate-action");
        DateTime now = runnable.Receipt.AcceptedUtc;
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            // Place all 32 suspended items before the runnable item regardless of GUID ordering.
            Assert.Equal(32, scope.Database.Execute(@"UPDATE umbfyInqivoWorkflowOutbox SET availableUtc = @0
WHERE executionId IN (SELECT e.id FROM umbfyInqivoWorkflowExecution e INNER JOIN umbfyInqivoSubmission s
ON s.id = e.submissionId WHERE s.formId = @1)", now.AddMinutes(-1), blocked.Attempt.FormId));
            scope.Complete();
        }

        var catalog = new WorkflowActionCatalog([new TestWorkflowProvider(), new TestWorkflowProvider("alternate-action")]);
        var handler = new RecordingMetadataExecutor("alternate-action");
        var executors = new WorkflowMetadataExecutors(catalog, [handler]);
        var engine = new NPocoWorkflowExecutionEngine(host.Get<IScopeProvider>(), catalog, new ManualWorkflowClock(now));
        int page = 1;
        Assert.Equal(WorkflowProcessResult.NoWork, engine.ProcessNextAvailable(blocked.Access.SiteRootKey, executors, ref page));
        Assert.Equal(2, page);
        Assert.Empty(handler.Calls);
        Assert.Equal(WorkflowProcessResult.Advanced, engine.ProcessNextAvailable(blocked.Access.SiteRootKey, executors, ref page));
        Assert.Single(handler.Calls);
        Assert.Equal(1, page);
        Assert.Equal(runnable.ExecutionId, handler.Calls[0].ExecutionId);
        using IScope read = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(32, read.Database.ExecuteScalar<int>(@"SELECT COUNT(*) FROM umbfyInqivoWorkflowExecution e
INNER JOIN umbfyInqivoSubmission s ON s.id = e.submissionId INNER JOIN umbfyInqivoWorkflowOutbox q ON q.executionId = e.id
WHERE s.formId = @0 AND e.attemptCount = 0 AND e.status = 0 AND q.leaseToken IS NULL AND q.leaseExpiresUtc IS NULL", blocked.Attempt.FormId));
    }

    [Fact]
    public void WorkflowEngine_ProcessesOrderedHistoricalSnapshot_AndRetainsCompletedLedger()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);

        // Workflow selection is fixed to the receipt, not the newest workflow or archive state.
        using IServiceScope services = host.Services.CreateScope();
        var forms = services.ServiceProvider.GetRequiredService<IFormStore>();
        _ = Success(forms.Publish(queued.Access, queued.Attempt.FormId, 2));
        Guid publication = Success(forms.GetVersion(queued.Access, queued.Attempt.FormId, 2)).Summary.Id;
        var configurations = new NPocoWorkflowConfigurationStore(host.Get<IScopeProvider>(), queued.Catalog);
        _ = Success(configurations.Publish(queued.Access, queued.Attempt.FormId, publication, 1, new([]), FullWorkflowLicence));
        _ = Success(forms.Archive(queued.Access, queued.Attempt.FormId, 3));

        var observed = new List<WorkflowStepContext>();
        WorkflowStepOutcome Execute(WorkflowStepContext context)
        {
            observed.Add(context);
            return WorkflowStepOutcome.Succeeded;
        }

        Assert.Equal(WorkflowProcessResult.NoWork, engine.ProcessNext(Guid.NewGuid(), Execute));
        Assert.Equal(WorkflowProcessResult.Advanced, engine.ProcessNext(queued.Access.SiteRootKey, Execute));
        var intermediate = ReadWorkflowSteps(queued.ExecutionId);
        Assert.Equal(new[] { (int)WorkflowRunState.Succeeded, (int)WorkflowRunState.Pending }, intermediate.Select(step => step.Status));
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId)!.LeaseToken);
        Assert.Equal(WorkflowProcessResult.Completed, NewEngine(queued, clock).ProcessNext(queued.Access.SiteRootKey, Execute));
        Assert.Equal(WorkflowProcessResult.NoWork, engine.ProcessNext(queued.Access.SiteRootKey, Execute));
        Assert.Equal(queued.Definition.Actions.Select(action => action.Id), observed.Select(context => context.ActionId));
        Assert.Equal(new[] { 1, 2 }, observed.Select(context => context.StepNumber));
        Assert.All(observed, context => Assert.Equal(1, context.Attempt));
        var execution = ReadWorkflowExecution(queued.ExecutionId);
        Assert.Equal(queued.Version.Id, execution.WorkflowVersionId);
        Assert.Equal((int)WorkflowRunState.Succeeded, execution.Status);
        Assert.Equal(2, execution.AttemptCount);
        Assert.NotNull(execution.CompletedUtc);
        Assert.Null(execution.FailureCode);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));
        Assert.All(ReadWorkflowSteps(queued.ExecutionId), step =>
        {
            Assert.Equal((int)WorkflowRunState.Succeeded, step.Status);
            Assert.Equal(1, step.AttemptCount);
            Assert.NotNull(step.CompletedUtc);
        });
        Assert.Single(ReadSubmissions(queued.Attempt.FormId));
    }

    [Fact]
    public async Task WorkflowEngine_ConcurrentClaimIsExclusive_AndExpiredLeaseCannotAdvanceAfterRestart()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        using var start = new Barrier(2);
        Task<WorkflowLease?> Claim() => Task.Run(() =>
        {
            var engine = NewEngine(queued, clock);
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return engine.TryClaimDue(queued.Access.SiteRootKey);
        });

        WorkflowLease?[] claims = await Task.WhenAll(Claim(), Claim());
        WorkflowLease first = Assert.Single(claims.OfType<WorkflowLease>());
        Assert.Single(claims, claim => claim is null);
        Assert.Equal(1, first.Attempt);
        Assert.Equal((int)WorkflowRunState.Running, ReadWorkflowExecution(queued.ExecutionId).Status);

        var restarted = NewEngine(queued, clock);
        int invoked = 0;
        WorkflowStepOutcome Execute(WorkflowStepContext context)
        {
            invoked++;
            return WorkflowStepOutcome.Succeeded;
        }

        Assert.Equal(WorkflowProcessResult.LeaseLost, restarted.ProcessClaim(first with { SiteRootKey = Guid.NewGuid() }, Execute));
        Assert.Equal(WorkflowProcessResult.LeaseLost, restarted.ProcessClaim(first with { ActionId = Guid.NewGuid() }, Execute));
        clock.Advance(TimeSpan.FromSeconds(NPocoWorkflowExecutionEngine.LeaseSeconds - 1));
        Assert.Null(restarted.TryClaimDue(queued.Access.SiteRootKey));
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(WorkflowProcessResult.LeaseLost, restarted.ProcessClaim(first, Execute));
        WorkflowLease second = Assert.IsType<WorkflowLease>(restarted.TryClaimDue(queued.Access.SiteRootKey));
        Assert.Equal(first.StepId, second.StepId);
        Assert.Equal(first.ActionId, second.ActionId);
        Assert.NotEqual(first.Token, second.Token);
        Assert.Equal(2, second.Attempt);
        Assert.Equal(WorkflowProcessResult.LeaseLost, restarted.ProcessClaim(first, Execute));
        Assert.Equal(0, invoked);
        Assert.Equal(WorkflowProcessResult.Advanced, restarted.ProcessClaim(second, Execute));
        Assert.Equal(WorkflowProcessResult.LeaseLost, restarted.ProcessClaim(second, Execute));
        WorkflowLease next = Assert.IsType<WorkflowLease>(NewEngine(queued, clock).TryClaimDue(queued.Access.SiteRootKey));
        Assert.Equal(queued.Definition.Actions[1].Id, next.ActionId);
        Assert.Equal(1, next.Attempt);
        Assert.Equal(WorkflowProcessResult.Completed, restarted.ProcessClaim(next, Execute));
        Assert.Equal(2, invoked);
        Assert.Equal(3, ReadWorkflowExecution(queued.ExecutionId).AttemptCount);
        Assert.Equal(new[] { 2, 1 }, ReadWorkflowSteps(queued.ExecutionId).Select(step => step.AttemptCount));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkflowEngine_BoundedBackoffAndExhaustion_PreserveEarlierSuccess(bool permanent)
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        Assert.Equal(WorkflowProcessResult.Advanced, engine.ProcessNext(queued.Access.SiteRootKey, _ => WorkflowStepOutcome.Succeeded));

        int invoked = 0;
        WorkflowStepOutcome Throw(WorkflowStepContext context)
        {
            invoked++;
            throw new InvalidOperationException("Synthetic exception text must never be persisted.");
        }
        Assert.Equal(WorkflowProcessResult.RetryScheduled, engine.ProcessNext(queued.Access.SiteRootKey, Throw));
        Assert.Equal(1, invoked);
        InqivoWorkflowOutboxDto queue = Assert.IsType<InqivoWorkflowOutboxDto>(ReadWorkflowQueue(queued.ExecutionId));
        Assert.Equal(clock.GetUtcNow().UtcDateTime.AddSeconds(30), queue.AvailableUtc);
        Assert.Null(queue.LeaseToken);
        Assert.Null(queue.LeaseExpiresUtc);
        Assert.Equal((int)WorkflowFailureCode.Retryable, ReadWorkflowExecution(queued.ExecutionId).FailureCode);
        clock.Advance(TimeSpan.FromSeconds(29));
        Assert.Null(engine.TryClaimDue(queued.Access.SiteRootKey));
        clock.Advance(TimeSpan.FromSeconds(1));

        if (permanent)
        {
            Assert.Equal(WorkflowProcessResult.DeadLettered, engine.ProcessNext(queued.Access.SiteRootKey, _ => WorkflowStepOutcome.PermanentFailure));
        }
        else
        {
            Assert.Equal(WorkflowProcessResult.RetryScheduled, engine.ProcessNext(queued.Access.SiteRootKey, _ => WorkflowStepOutcome.RetryableFailure));
            Assert.Equal(clock.GetUtcNow().UtcDateTime.AddSeconds(60), ReadWorkflowQueue(queued.ExecutionId)!.AvailableUtc);
            clock.Advance(TimeSpan.FromSeconds(59));
            Assert.Null(engine.TryClaimDue(queued.Access.SiteRootKey));
            clock.Advance(TimeSpan.FromSeconds(1));
            Assert.Equal(WorkflowProcessResult.DeadLettered, engine.ProcessNext(queued.Access.SiteRootKey, _ => WorkflowStepOutcome.RetryableFailure));
        }

        InqivoWorkflowExecutionDto execution = ReadWorkflowExecution(queued.ExecutionId);
        Assert.Equal((int)WorkflowRunState.DeadLettered, execution.Status);
        Assert.Equal((int)(permanent ? WorkflowFailureCode.Permanent : WorkflowFailureCode.AttemptsExhausted), execution.FailureCode);
        Assert.NotNull(execution.CompletedUtc);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));
        var steps = ReadWorkflowSteps(queued.ExecutionId);
        Assert.Equal((int)WorkflowRunState.Succeeded, steps[0].Status);
        Assert.Equal(1, steps[0].AttemptCount);
        Assert.Equal((int)WorkflowRunState.DeadLettered, steps[1].Status);
        Assert.Equal(permanent ? 2 : 3, steps[1].AttemptCount);
        Assert.Equal(execution.FailureCode, steps[1].FailureCode);
        Assert.Null(engine.TryClaimDue(queued.Access.SiteRootKey));
    }

    [Fact]
    public void WorkflowEngine_ExpiryDuringMetadataCallbackCannotCommitCheckpoint()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.ProcessClaim(lease, _ =>
        {
            clock.Advance(TimeSpan.FromSeconds(NPocoWorkflowExecutionEngine.LeaseSeconds));
            return WorkflowStepOutcome.Succeeded;
        }));
        Assert.Equal((int)WorkflowRunState.Running, ReadWorkflowSteps(queued.ExecutionId)[0].Status);
        WorkflowLease recovered = Assert.IsType<WorkflowLease>(NewEngine(queued, clock).TryClaimDue(queued.Access.SiteRootKey));
        Assert.Equal(lease.StepId, recovered.StepId);
        Assert.Equal(2, recovered.Attempt);
        Assert.NotEqual(lease.Token, recovered.Token);
    }

    [Fact]
    public void WorkflowEngine_FinalExpiredClaimDeadLettersWithoutAnotherInvocation()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        for (int i = 1; i <= NPocoWorkflowExecutionEngine.MaxAttemptsPerStep; i++)
        {
            WorkflowLease lease = Assert.IsType<WorkflowLease>(NewEngine(queued, clock).TryClaimDue(queued.Access.SiteRootKey));
            Assert.Equal(i, lease.Attempt);
            clock.Advance(TimeSpan.FromSeconds(NPocoWorkflowExecutionEngine.LeaseSeconds));
        }
        Assert.Null(NewEngine(queued, clock).TryClaimDue(queued.Access.SiteRootKey));
        var execution = ReadWorkflowExecution(queued.ExecutionId);
        Assert.Equal((int)WorkflowRunState.DeadLettered, execution.Status);
        Assert.Equal((int)WorkflowFailureCode.AttemptsExhausted, execution.FailureCode);
        Assert.Equal(NPocoWorkflowExecutionEngine.MaxAttemptsPerStep, execution.AttemptCount);
        Assert.Equal((int)WorkflowRunState.DeadLettered, ReadWorkflowSteps(queued.ExecutionId)[0].Status);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void WorkflowEngine_CorruptSnapshotOrCheckpointCannotInvokeCallback(int corruption)
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        QueuedWorkflow other = CreateQueuedWorkflow();
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            switch (corruption)
            {
                case 0:
                    scope.Database.Execute("UPDATE umbfyInqivoWorkflowExecution SET workflowVersionId = @0 WHERE id = @1", other.Version.Id, queued.ExecutionId);
                    break;
                case 1:
                    scope.Database.Execute("UPDATE umbfyInqivoWorkflowVersion SET definitionJson = @0 WHERE id = @1", "{\"actions\":[{}]}", queued.Version.Id);
                    break;
                default:
                    scope.Database.Execute("UPDATE umbfyInqivoWorkflowStep SET actionId = @0 WHERE executionId = @1 AND stepNumber = 1", Guid.NewGuid(), queued.ExecutionId);
                    break;
            }
            scope.Complete();
        }

        int invoked = 0;
        var engine = NewEngine(queued, new ManualWorkflowClock(queued.Receipt.AcceptedUtc.AddSeconds(1)));
        Assert.Equal(WorkflowProcessResult.NoWork, engine.ProcessNext(queued.Access.SiteRootKey, _ =>
        {
            invoked++;
            return WorkflowStepOutcome.Succeeded;
        }));
        Assert.Equal(0, invoked);
        var execution = ReadWorkflowExecution(queued.ExecutionId);
        Assert.Equal((int)WorkflowRunState.DeadLettered, execution.Status);
        Assert.Equal((int)WorkflowFailureCode.InvalidStoredDefinition, execution.FailureCode);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));
        Assert.Equal((int)WorkflowRunState.Pending, ReadWorkflowExecution(other.ExecutionId).Status);
        Assert.NotNull(ReadWorkflowQueue(other.ExecutionId));
    }

    [Fact]
    public void WorkflowEngine_ErasureInvalidatesLiveLeaseAndPreventsCallbackAndReplay()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        var erases = new NPocoSubmissionErasureStore(host.Get<IScopeProvider>());
        Assert.Equal(FormOperationStatus.NotFound, erases.Erase(NewAccess(), queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(FormOperationStatus.Success, erases.Erase(queued.Access, queued.Attempt.FormId, queued.Receipt.Id));
        int invoked = 0;
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.ProcessClaim(lease, _ =>
        {
            invoked++;
            return WorkflowStepOutcome.Succeeded;
        }));
        Assert.Equal(0, invoked);
        Assert.Null(engine.TryClaimDue(queued.Access.SiteRootKey));
        AssertWorkflowRecords(queued.ExecutionId, 0);
        Assert.Empty(ReadSubmissions(queued.Attempt.FormId));
        var accepts = new NPocoSubmissionStore(host.Get<IScopeProvider>(), queued.Catalog);
        Assert.Equal(SubmissionStatus.IdempotencyConflict, accepts.Accept(new(queued.Access.SiteRootKey), queued.Attempt).Status);
        Assert.Single(erases.History(queued.Access, 1, 20).Items);
    }

    [Fact]
    public async Task WorkflowEngine_ConcurrentErasureAndCheckpointLeaveNoExecutionOrQueue()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        WorkflowLease lease = Assert.IsType<WorkflowLease>(NewEngine(queued, clock).TryClaimDue(queued.Access.SiteRootKey));
        using var start = new Barrier(2);
        Task<WorkflowProcessResult> checkpoint = Task.Run(() =>
        {
            var engine = NewEngine(queued, clock);
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return engine.ProcessClaim(lease, _ => WorkflowStepOutcome.Succeeded);
        });
        Task<FormOperationStatus> erasure = Task.Run(() =>
        {
            var erases = new NPocoSubmissionErasureStore(host.Get<IScopeProvider>());
            Assert.True(start.SignalAndWait(TimeSpan.FromSeconds(30)));
            return erases.Erase(queued.Access, queued.Attempt.FormId, queued.Receipt.Id);
        });
        await Task.WhenAll(checkpoint, erasure);
        Assert.Equal(FormOperationStatus.Success, await erasure);
        Assert.Contains(await checkpoint, new[] { WorkflowProcessResult.Advanced, WorkflowProcessResult.LeaseLost });
        AssertWorkflowRecords(queued.ExecutionId, 0);
        Assert.Empty(ReadSubmissions(queued.Attempt.FormId));
        Assert.Null(NewEngine(queued, clock).TryClaimDue(queued.Access.SiteRootKey));
    }

    [Fact]
    public void WorkflowEngine_CheckpointFailureRollsBackAndCanBeSafelyRetried()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        const string trigger = "inqivo_test_fail_checkpoint";
        using (IScope setup = host.Get<IScopeProvider>().CreateScope())
        {
            string sql = host.UsesSqlServer
                ? $"CREATE TRIGGER {trigger} ON umbfyInqivoWorkflowExecution AFTER UPDATE AS BEGIN IF EXISTS (SELECT 1 FROM inserted WHERE status = 0) THROW 51000, 'Synthetic checkpoint failure', 1; END"
                : $"CREATE TRIGGER {trigger} BEFORE UPDATE ON umbfyInqivoWorkflowExecution WHEN NEW.status = 0 BEGIN SELECT RAISE(ABORT, 'Synthetic checkpoint failure'); END";
            setup.Database.Execute(sql);
            setup.Complete();
        }
        try
        {
            Assert.ThrowsAny<Exception>(() => engine.ProcessClaim(lease, _ => WorkflowStepOutcome.Succeeded));
            Assert.Equal((int)WorkflowRunState.Running, ReadWorkflowExecution(queued.ExecutionId).Status);
            Assert.Equal((int)WorkflowRunState.Running, ReadWorkflowSteps(queued.ExecutionId)[0].Status);
            Assert.Equal(lease.Token, ReadWorkflowQueue(queued.ExecutionId)!.LeaseToken);
        }
        finally
        {
            using IScope cleanup = host.Get<IScopeProvider>().CreateScope();
            cleanup.Database.Execute($"DROP TRIGGER {trigger}");
            cleanup.Complete();
        }
        Assert.Equal(WorkflowProcessResult.Advanced, engine.ProcessClaim(lease, _ => WorkflowStepOutcome.Succeeded));
        Assert.Equal(WorkflowProcessResult.Completed, engine.ProcessNext(queued.Access.SiteRootKey, _ => WorkflowStepOutcome.Succeeded));
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));
    }

    [Fact]
    public async Task WorkflowEmail_UsesOptInAndImmutableRecipient_AndCompletesOrderedSteps()
    {
        var type = new ContentType(host.Get<IShortStringHelper>(), Constants.System.Root)
        {
            Key = Guid.NewGuid(), Alias = "inqivoEmail" + Guid.NewGuid().ToString("N"),
            Name = "Email worker root", AllowedAsRoot = true,
        };
        Assert.True((await host.Get<IContentTypeService>().CreateAsync(type, Constants.Security.SuperUserKey)).Success);
        IContent root = host.Get<IContentService>().Create("Email site", Constants.System.Root, type.Alias);
        Assert.True(host.Get<IContentService>().Save(root).Success);
        QueuedWorkflow queued = CreateEmailWorkflow(root.Key);
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        var transport = new RecordingEmailTransport(() =>
        {
            Assert.Equal((int)WorkflowFailureCode.EmailDispatchStarted, ReadWorkflowExecution(queued.ExecutionId).FailureCode);
        });
        var config = EmailConfiguration(root.Key, enabled: false);
        var email = new WorkflowEmailDelivery(config, transport);
        var free = new WorkerEntitlements(pro: false);
        var cycle = new WorkflowProcessorCycle(host.Get<IRuntimeState>(), host.Get<IEntityService>(), engine, new(queued.Catalog, []), free, email);
        Assert.Equal(WorkflowProcessResult.NoWork, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        Assert.Equal(0, ReadWorkflowExecution(queued.ExecutionId).AttemptCount);
        Assert.Empty(transport.Messages);
        config[$"{WorkflowEmailPolicy.Path}:{root.Key:D}:Enabled"] = "true";
        Assert.Equal(WorkflowProcessResult.NoWork, (await cycle.RunOneAsync(Guid.NewGuid(), 1, default)).Result);
        Assert.Equal(WorkflowProcessResult.Advanced, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        Assert.Equal(WorkflowProcessResult.Completed, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        Assert.Equal(2, transport.Messages.Count);
        Assert.Equal(0, free.Calls);
        Assert.Equal("team@example.invalid", Assert.Single(transport.Messages[0].To));
        Assert.Equal("visitor@example.invalid", Assert.Single(transport.Messages[1].To));
        Assert.All(transport.Messages, message =>
        {
            Assert.DoesNotContain("Sample", message.Body, StringComparison.Ordinal);
            Assert.DoesNotContain("visitor@example.invalid", message.Body, StringComparison.Ordinal);
        });
        Assert.Equal((int)WorkflowRunState.Succeeded, ReadWorkflowExecution(queued.ExecutionId).Status);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkflowEmail_UnknownOrAbandonedDispatch_IsNeverRetried(bool abandoned)
    {
        QueuedWorkflow queued = CreateEmailWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        WorkflowEmailPolicy policy = Assert.IsType<WorkflowEmailPolicy>(
            WorkflowEmailPolicy.Read(EmailConfiguration(queued.Access.SiteRootKey), queued.Access.SiteRootKey, "forms@example.invalid"));
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        Guid foreign = Guid.NewGuid();
        WorkflowEmailPolicy foreignPolicy = Assert.IsType<WorkflowEmailPolicy>(
            WorkflowEmailPolicy.Read(EmailConfiguration(foreign), foreign, "forms@example.invalid"));
        Assert.Null(engine.PrepareEmail(lease, foreignPolicy).Message);
        Assert.Null(engine.PrepareEmail(lease with { Token = Guid.NewGuid() }, policy).Message);
        Assert.NotNull(engine.PrepareEmail(lease, policy).Message);
        Assert.Null(engine.PrepareEmail(lease, policy).Message);
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.ProcessClaim(lease, _ => throw new InvalidOperationException()));
        if (abandoned)
            clock.Advance(TimeSpan.FromSeconds(NPocoWorkflowExecutionEngine.LeaseSeconds + 1));
        else
            Assert.Equal(WorkflowProcessResult.DeadLettered, engine.CompleteEmail(lease, delivered: false));
        Assert.Null(NewEngine(queued, clock).TryClaimDue(queued.Access.SiteRootKey));
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.CompleteEmail(lease, delivered: true));
        var execution = ReadWorkflowExecution(queued.ExecutionId);
        Assert.Equal((int)WorkflowRunState.DeadLettered, execution.Status);
        Assert.Equal((int)WorkflowFailureCode.EmailOutcomeUnknown, execution.FailureCode);
        Assert.Equal(1, execution.AttemptCount);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkflowEmail_ErasureBeforeReservationBlocksSend_AndLateCompletionCannotRecreate(bool reserved)
    {
        QueuedWorkflow queued = CreateEmailWorkflow();
        var engine = NewEngine(queued, new ManualWorkflowClock(queued.Receipt.AcceptedUtc));
        WorkflowEmailPolicy policy = Assert.IsType<WorkflowEmailPolicy>(
            WorkflowEmailPolicy.Read(EmailConfiguration(queued.Access.SiteRootKey), queued.Access.SiteRootKey, "forms@example.invalid"));
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        if (reserved)
            Assert.NotNull(engine.PrepareEmail(lease, policy).Message);
        var erases = new NPocoSubmissionErasureStore(host.Get<IScopeProvider>());
        Assert.Equal(FormOperationStatus.Success, erases.Erase(queued.Access, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Null(engine.PrepareEmail(lease, policy).Message);
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.CompleteEmail(lease, delivered: true));
        AssertWorkflowRecords(queued.ExecutionId, 0);
        Assert.Empty(ReadSubmissions(queued.Attempt.FormId));
    }

    [Fact]
    public void WorkflowEmail_PolicyFailsClosedAndRejectsMalformedRecipients()
    {
        Guid root = Guid.NewGuid();
        var config = EmailConfiguration(root);
        Assert.Null(WorkflowEmailPolicy.Read(config, Guid.NewGuid(), "forms@example.invalid"));
        Assert.Null(WorkflowEmailPolicy.Read(config, root, "Sender <forms@example.invalid>"));
        config[$"{WorkflowEmailPolicy.Path}:{root:D}:NotificationRecipients:1"] = "bad\r\nrecipient@example.invalid";
        Assert.Null(WorkflowEmailPolicy.Read(config, root, "forms@example.invalid"));
        config[$"{WorkflowEmailPolicy.Path}:{root:D}:NotificationRecipients:1"] = "team@example.invalid";
        Assert.Null(WorkflowEmailPolicy.Read(config, root, "forms@example.invalid"));
    }

    private static Microsoft.Extensions.Configuration.IConfigurationRoot EmailConfiguration(Guid root, bool enabled = true) =>
        new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{WorkflowProcessorSettings.Path}:Enabled"] = "true",
            [$"{WorkflowProcessorSettings.Path}:SiteRootKeys:0"] = root.ToString("D"),
            [$"{WorkflowEmailPolicy.Path}:{root:D}:Enabled"] = enabled.ToString(),
            [$"{WorkflowEmailPolicy.Path}:{root:D}:ConfirmationEnabled"] = "true",
            [$"{WorkflowEmailPolicy.Path}:{root:D}:NotificationRecipients:0"] = "team@example.invalid",
        }).Build();

    private sealed class RecordingEmailTransport(Action onSend) : IWorkflowEmailTransport
    {
        public string ConfiguredFrom => "forms@example.invalid";
        public List<WorkflowEmailMessage> Messages { get; } = [];

        public Task SendAsync(WorkflowEmailMessage message, CancellationToken cancellationToken)
        {
            onSend();
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }

    private QueuedWorkflow CreateEmailWorkflow(Guid? root = null)
    {
        FormSiteAccess access = root is Guid key ? new(key, Guid.NewGuid()) : NewAccess();
        FormDefinition form = SubmissionDefinition();
        var email = new FormField(Guid.NewGuid(), FormFieldKind.Email, "Email", true, "", []);
        form = form with { Fields = [.. form.Fields, email] };
        SubmissionAttempt attempt = CreatePublishedAttempt(access, form) with
        {
            Fields = [.. SubmissionFields(form), new(email.Id, ["visitor@example.invalid"])],
        };
        var definition = new WorkflowDefinition([
            new(Guid.NewGuid(), "notification-email", []),
            new(Guid.NewGuid(), "confirmation-email", [new("recipient", email.Id)]),
        ]);
        var catalog = new WorkflowActionCatalog([new ConfirmationEmailWorkflowDescriptor(), new NotificationEmailWorkflowDescriptor()]);
        var configurations = new NPocoWorkflowConfigurationStore(host.Get<IScopeProvider>(), catalog);
        WorkflowVersionSummary version = Success(configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 0, definition, FullWorkflowLicence));
        var accepts = new NPocoSubmissionStore(host.Get<IScopeProvider>(), catalog);
        SubmissionReceipt receipt = Assert.IsType<SubmissionReceipt>(accepts.Accept(new(access.SiteRootKey), attempt).Receipt);
        Guid executionId = AssertQueuedWorkflow(receipt, version.Id, definition);
        return new(access, attempt, definition, version, receipt, executionId, catalog);
    }

    [Fact]
    public async Task WorkflowWebhook_UsesOptInAndPersistsReservationBeforeSend_AndCompletes()
    {
        var type = new ContentType(host.Get<IShortStringHelper>(), Constants.System.Root)
        {
            Key = Guid.NewGuid(), Alias = "inqivoWebhook" + Guid.NewGuid().ToString("N"),
            Name = "Webhook worker root", AllowedAsRoot = true,
        };
        Assert.True((await host.Get<IContentTypeService>().CreateAsync(type, Constants.Security.SuperUserKey)).Success);
        IContent root = host.Get<IContentService>().Create("Webhook site", Constants.System.Root, type.Alias);
        Assert.True(host.Get<IContentService>().Save(root).Success);
        QueuedWorkflow queued = CreateWebhookWorkflow(root.Key);
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        var transport = new RecordingWebhookTransport(() =>
        {
            Assert.Equal((int)WorkflowFailureCode.WebhookDispatchStarted, ReadWorkflowExecution(queued.ExecutionId).FailureCode);
        });
        var config = WebhookConfiguration(root.Key, enabled: false);
        var webhook = new WorkflowWebhookDelivery(config, transport);
        var licence = new WorkerEntitlements(pro: false);
        var cycle = new WorkflowProcessorCycle(host.Get<IRuntimeState>(), host.Get<IEntityService>(), engine, new(queued.Catalog, []), licence, webhook: webhook);
        Assert.Equal(WorkflowProcessResult.NoWork, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        Assert.Equal(0, ReadWorkflowExecution(queued.ExecutionId).AttemptCount);
        Assert.Empty(transport.Requests);
        config[$"{WorkflowWebhookPolicy.Path}:{root.Key:D}:Enabled"] = "true";
        Assert.Equal(WorkflowProcessResult.NoWork, (await cycle.RunOneAsync(Guid.NewGuid(), 1, default)).Result);

        // Free/expired: no claim, no attempt, no dispatch. A licence loss after claiming
        // likewise returns the unstarted step without spending an attempt.
        Assert.Equal(WorkflowProcessResult.NoWork, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        Assert.Equal(0, ReadWorkflowExecution(queued.ExecutionId).AttemptCount);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId)!.LeaseToken);
        licence.Decisions.Enqueue(true);
        licence.Decisions.Enqueue(false);
        Assert.Equal(WorkflowProcessResult.NoWork, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        Assert.Equal(0, ReadWorkflowExecution(queued.ExecutionId).AttemptCount);
        Assert.Equal(0, Assert.Single(ReadWorkflowSteps(queued.ExecutionId)).AttemptCount);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId)!.LeaseToken);
        Assert.Empty(transport.Requests);

        licence.Pro = true;
        Assert.Equal(WorkflowProcessResult.Completed, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        var request = Assert.Single(transport.Requests);
        Assert.Equal(Assert.Single(ReadWorkflowSteps(queued.ExecutionId)).Id, request.DeliveryId);
        string json = System.Text.Encoding.UTF8.GetString(request.Body);
        Assert.DoesNotContain("Sample", json, StringComparison.Ordinal);
        Assert.DoesNotContain(queued.Receipt.Id.ToString(), json, StringComparison.Ordinal);
        Assert.Equal(WorkflowProcessResult.NoWork, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        Assert.Single(transport.Requests);
        Assert.Equal((int)WorkflowRunState.Succeeded, ReadWorkflowExecution(queued.ExecutionId).Status);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkflowWebhook_UnknownOrAbandonedDispatch_IsNeverRetried(bool abandoned)
    {
        QueuedWorkflow queued = CreateWebhookWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        WorkflowWebhookPolicy policy = Assert.IsType<WorkflowWebhookPolicy>(
            WorkflowWebhookPolicy.Read(WebhookConfiguration(queued.Access.SiteRootKey), queued.Access.SiteRootKey));
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        Guid foreign = Guid.NewGuid();
        WorkflowWebhookPolicy foreignPolicy = Assert.IsType<WorkflowWebhookPolicy>(
            WorkflowWebhookPolicy.Read(WebhookConfiguration(foreign), foreign));
        Assert.Null(engine.PrepareWebhook(lease, foreignPolicy).Request);
        Assert.Null(engine.PrepareWebhook(lease with { Token = Guid.NewGuid() }, policy).Request);
        Assert.NotNull(engine.PrepareWebhook(lease, policy).Request);
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.DeferUnstartedClaim(lease));
        Assert.Null(engine.PrepareWebhook(lease, policy).Request);
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.ProcessClaim(lease, _ => throw new InvalidOperationException()));
        if (abandoned)
            clock.Advance(TimeSpan.FromSeconds(NPocoWorkflowExecutionEngine.LeaseSeconds + 1));
        else
            Assert.Equal(WorkflowProcessResult.DeadLettered, engine.CompleteWebhook(lease, delivered: false));
        int page = 1;
        // An already reserved dispatch is terminal even when all paid actions are unavailable.
        Assert.Null(NewEngine(queued, clock).ClaimNextAvailable(queued.Access.SiteRootKey, _ => false, ref page));
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.CompleteWebhook(lease, delivered: true));
        var execution = ReadWorkflowExecution(queued.ExecutionId);
        Assert.Equal((int)WorkflowRunState.DeadLettered, execution.Status);
        Assert.Equal((int)WorkflowFailureCode.WebhookOutcomeUnknown, execution.FailureCode);
        Assert.Equal(1, execution.AttemptCount);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WorkflowWebhook_ErasureBeforeReservationBlocksSend_AndLateCompletionCannotRecreate(bool reserved)
    {
        QueuedWorkflow queued = CreateWebhookWorkflow();
        var engine = NewEngine(queued, new ManualWorkflowClock(queued.Receipt.AcceptedUtc));
        WorkflowWebhookPolicy policy = Assert.IsType<WorkflowWebhookPolicy>(
            WorkflowWebhookPolicy.Read(WebhookConfiguration(queued.Access.SiteRootKey), queued.Access.SiteRootKey));
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        if (reserved)
            Assert.NotNull(engine.PrepareWebhook(lease, policy).Request);
        var erases = new NPocoSubmissionErasureStore(host.Get<IScopeProvider>());
        Assert.Equal(FormOperationStatus.Success, erases.Erase(queued.Access, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Null(engine.PrepareWebhook(lease, policy).Request);
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.CompleteWebhook(lease, delivered: true));
        AssertWorkflowRecords(queued.ExecutionId, 0);
        Assert.Empty(ReadSubmissions(queued.Attempt.FormId));
    }

    private static Microsoft.Extensions.Configuration.IConfigurationRoot WebhookConfiguration(Guid root, bool enabled = true) =>
        new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{WorkflowProcessorSettings.Path}:Enabled"] = "true",
            [$"{WorkflowProcessorSettings.Path}:SiteRootKeys:0"] = root.ToString("D"),
            [$"{WorkflowWebhookPolicy.Path}:{root:D}:Enabled"] = enabled.ToString(),
            [$"{WorkflowWebhookPolicy.Path}:{root:D}:Endpoint"] = "https://hooks.example.com/events",
            [$"{WorkflowWebhookPolicy.Path}:{root:D}:SigningKey"] = Convert.ToBase64String(new byte[32]),
        }).Build();

    private sealed class RecordingWebhookTransport(Action onSend) : IWorkflowWebhookTransport
    {
        public List<WorkflowWebhookRequest> Requests { get; } = [];

        public Task<bool> SendAsync(WorkflowWebhookRequest request, CancellationToken cancellationToken)
        {
            onSend();
            Requests.Add(request);
            return Task.FromResult(true);
        }
    }

    private QueuedWorkflow CreateWebhookWorkflow(Guid? root = null)
    {
        FormSiteAccess access = root is Guid key ? new(key, Guid.NewGuid()) : NewAccess();
        FormDefinition form = SubmissionDefinition();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, form);
        var definition = new WorkflowDefinition([new(Guid.NewGuid(), WorkflowWebhookPolicy.Alias, [])]);
        var catalog = new WorkflowActionCatalog([new WebhookWorkflowDescriptor()]);
        var configurations = new NPocoWorkflowConfigurationStore(host.Get<IScopeProvider>(), catalog);
        WorkflowVersionSummary version = Success(configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 0, definition, FullWorkflowLicence));
        var accepts = new NPocoSubmissionStore(host.Get<IScopeProvider>(), catalog);
        SubmissionReceipt receipt = Assert.IsType<SubmissionReceipt>(accepts.Accept(new(access.SiteRootKey), attempt).Receipt);
        Guid executionId = AssertQueuedWorkflow(receipt, version.Id, definition);
        return new(access, attempt, definition, version, receipt, executionId, catalog);
    }

    [Fact]
    public async Task WorkflowLead_OptIn_UsesHistoricalMappings_AndCreatesOneSourceOwnedPair()
    {
        var type = new ContentType(host.Get<IShortStringHelper>(), Constants.System.Root)
        {
            Key = Guid.NewGuid(), Alias = "inqivoLeadFlow" + Guid.NewGuid().ToString("N"),
            Name = "Lead automation root", AllowedAsRoot = true,
        };
        Assert.True((await host.Get<IContentTypeService>().CreateAsync(type, Constants.Security.SuperUserKey)).Success);
        IContent root = host.Get<IContentService>().Create("Lead automation site", Constants.System.Root, type.Alias);
        Assert.True(host.Get<IContentService>().Save(root).Success);
        QueuedWorkflow queued = CreateLeadWorkflow(root.Key);
        var engine = NewEngine(queued, new ManualWorkflowClock(queued.Receipt.AcceptedUtc));
        var config = LeadConfiguration(root.Key, enabled: false);
        var automation = new WorkflowLeadAutomation(config);
        var licence = new WorkerEntitlements(pro: false);
        var cycle = new WorkflowProcessorCycle(host.Get<IRuntimeState>(), host.Get<IEntityService>(), engine, new(queued.Catalog, []), licence, leads: automation);
        Assert.Equal(WorkflowProcessResult.NoWork, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        Assert.Null(ReadOrigin(queued.Receipt.Id));
        Assert.Equal(0, ReadWorkflowExecution(queued.ExecutionId).AttemptCount);
        config[$"{WorkflowLeadPolicy.Path}:{root.Key:D}:Enabled"] = "true";
        Assert.Equal(WorkflowProcessResult.NoWork, (await cycle.RunOneAsync(Guid.NewGuid(), 1, default)).Result);
        Assert.Equal(WorkflowProcessResult.NoWork, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        Assert.Null(ReadOrigin(queued.Receipt.Id));
        Assert.Equal(0, ReadWorkflowExecution(queued.ExecutionId).AttemptCount);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId)!.LeaseToken);
        licence.Pro = true;
        var store = new NPocoLeadStore(host.Get<IScopeProvider>());
        var independent = Success(store.CreateContact(queued.Access, "Independent", "visitor@example.invalid", null));
        Assert.Equal(WorkflowProcessResult.Advanced, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        var origin = Assert.IsType<InqivoWorkflowLeadOriginDto>(ReadOrigin(queued.Receipt.Id));
        var contact = Success(store.GetContact(queued.Access, origin.ContactId));
        var lead = Success(store.GetLead(queued.Access, origin.LeadId));
        Assert.True(contact.SourceOwned);
        Assert.True(lead.SourceOwned);
        Assert.NotEqual(independent.Id, contact.Id);
        Assert.Equal("Sample", contact.DisplayName);
        Assert.Equal("visitor@example.invalid", contact.Email);
        Assert.Equal("+44 123", contact.Phone);
        Assert.Equal("Sample", lead.DisplayName);
        Assert.Equal((int)LeadStatus.New, lead.Status);
        Assert.Equal(contact.Id, lead.ContactId);
        Assert.Equal(1, CountAssociations(queued.Receipt.Id));
        var activity = Assert.Single(store.History(queued.Access, lead.Id, 1, 20).Items);
        Assert.Equal((int)LeadActivityKind.WorkflowCreated, activity.Kind);
        Assert.Equal(Guid.Empty, activity.ActorKey);
        Assert.Equal(WorkflowProcessResult.Completed, (await cycle.RunOneAsync(root.Key, 1, default)).Result);
        Assert.Equal(origin.Id, ReadOrigin(queued.Receipt.Id)!.Id);
        Assert.Equal(2, store.ListContacts(queued.Access, 1, 20, "").Total);
        Assert.Equal(1, store.ListLeads(queued.Access, 1, 20, "", null).Total);
        Assert.Equal((int)WorkflowRunState.Succeeded, ReadWorkflowExecution(queued.ExecutionId).Status);
    }

    [Fact]
    public void WorkflowLead_BlocksUnrelatedReuse_AndErasesOwnedDataWithSubmission()
    {
        QueuedWorkflow queued = CreateLeadWorkflow();
        QueuedWorkflow other = CreateQueuedWorkflow(queued.Access.SiteRootKey);
        var engine = NewEngine(queued, new ManualWorkflowClock(queued.Receipt.AcceptedUtc));
        WorkflowLeadPolicy policy = Assert.IsType<WorkflowLeadPolicy>(WorkflowLeadPolicy.Read(LeadConfiguration(queued.Access.SiteRootKey), queued.Access.SiteRootKey));
        // Both receipts on one site; filter to the concrete executable action.
        int page = 1;
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.ClaimNextAvailable(queued.Access.SiteRootKey, alias => alias == WorkflowLeadPolicy.Alias, ref page));
        Assert.Equal(WorkflowProcessResult.Advanced, engine.ProcessLead(lease, policy));
        var origin = Assert.IsType<InqivoWorkflowLeadOriginDto>(ReadOrigin(queued.Receipt.Id));
        var store = new NPocoLeadStore(host.Get<IScopeProvider>());
        var independentContact = Success(store.CreateContact(queued.Access, "Independent", "visitor@example.invalid", null));
        var independentLead = Success(store.CreateLead(queued.Access, "Independent", independentContact.Id));
        Assert.Equal(FormOperationStatus.Conflict, store.CreateLead(queued.Access, "Reuse", origin.ContactId).Status);
        Assert.Equal(FormOperationStatus.Conflict, store.UpdateLead(queued.Access, independentLead.Id, independentLead.Revision, "Reuse", origin.ContactId, LeadStatus.New).Status);
        Assert.Equal(FormOperationStatus.Conflict, store.UpdateLead(queued.Access, origin.LeadId, 1, "Detach", null, LeadStatus.New).Status);
        Assert.Equal(FormOperationStatus.Conflict, store.LinkSubmission(queued.Access, origin.LeadId, other.Attempt.FormId, other.Receipt.Id));
        Assert.Equal(FormOperationStatus.Conflict, store.UnlinkSubmission(queued.Access, origin.LeadId, queued.Attempt.FormId, queued.Receipt.Id));
        var lead = Success(store.AddNote(queued.Access, origin.LeadId, 1, "Private synthetic note"));
        _ = Success(store.SetFollowUp(queued.Access, lead.Id, lead.Revision, new DateOnly(2027, 1, 5)));
        var erases = new NPocoSubmissionErasureStore(host.Get<IScopeProvider>());
        Assert.Equal(FormOperationStatus.NotFound, erases.Erase(NewAccess(), queued.Attempt.FormId, queued.Receipt.Id));
        string trigger = "inqivoSourceErase" + Guid.NewGuid().ToString("N");
        using (IScope setup = host.Get<IScopeProvider>().CreateScope())
        {
            setup.Database.Execute(host.UsesSqlServer
                ? $"CREATE TRIGGER {trigger} ON umbfyInqivoSubmissionErasure AFTER INSERT AS BEGIN THROW 51000, 'Synthetic erasure failure', 1; END"
                : $"CREATE TRIGGER {trigger} BEFORE INSERT ON umbfyInqivoSubmissionErasure BEGIN SELECT RAISE(ABORT, 'Synthetic erasure failure'); END");
            setup.Complete();
        }
        try
        {
            Assert.ThrowsAny<Exception>(() => erases.Erase(queued.Access, queued.Attempt.FormId, queued.Receipt.Id));
            Assert.Equal(origin.Id, ReadOrigin(queued.Receipt.Id)!.Id);
            Assert.Equal(origin.LeadId, Success(store.GetLead(queued.Access, origin.LeadId)).Id);
            Assert.Equal(origin.ContactId, Success(store.GetContact(queued.Access, origin.ContactId)).Id);
            Assert.Single(Success(store.ListNotes(queued.Access, origin.LeadId, 1, 20)).Items);
            Assert.Equal(1, CountAssociations(queued.Receipt.Id));
        }
        finally
        {
            using IScope cleanup = host.Get<IScopeProvider>().CreateScope();
            cleanup.Database.Execute($"DROP TRIGGER {trigger}");
            cleanup.Complete();
        }
        Assert.Equal(FormOperationStatus.Success, erases.Erase(queued.Access, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Null(ReadOrigin(queued.Receipt.Id));
        Assert.Equal(FormOperationStatus.NotFound, store.GetLead(queued.Access, origin.LeadId).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.GetContact(queued.Access, origin.ContactId).Status);
        Assert.Empty(store.History(queued.Access, origin.LeadId, 1, 20).Items);
        Assert.Equal(independentLead.Id, Success(store.GetLead(queued.Access, independentLead.Id)).Id);
        Assert.Equal(independentContact.Id, Success(store.GetContact(queued.Access, independentContact.Id)).Id);
        AssertWorkflowRecords(queued.ExecutionId, 0);
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.ProcessLead(lease, policy));
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(0, scope.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLeadNote WHERE leadId = @0", origin.LeadId));
        Assert.Equal(0, scope.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLeadWork WHERE leadId = @0", origin.LeadId));
    }

    [Fact]
    public void WorkflowLead_CorruptOriginCannotEraseIndependentPair()
    {
        QueuedWorkflow queued = CreateLeadWorkflow();
        var engine = NewEngine(queued, new ManualWorkflowClock(queued.Receipt.AcceptedUtc));
        var policy = Assert.IsType<WorkflowLeadPolicy>(WorkflowLeadPolicy.Read(LeadConfiguration(queued.Access.SiteRootKey), queued.Access.SiteRootKey));
        Assert.Equal(WorkflowProcessResult.Advanced, engine.ProcessLead(Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey)), policy));
        var origin = Assert.IsType<InqivoWorkflowLeadOriginDto>(ReadOrigin(queued.Receipt.Id));
        var store = new NPocoLeadStore(host.Get<IScopeProvider>());
        var independentContact = Success(store.CreateContact(queued.Access, "Independent", null, null));
        var independentLead = Success(store.CreateLead(queued.Access, "Independent", independentContact.Id));
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute("UPDATE umbfyInqivoWorkflowLeadOrigin SET contactId = @0, leadId = @1 WHERE id = @2",
                independentContact.Id, independentLead.Id, origin.Id);
            scope.Complete();
        }
        var erases = new NPocoSubmissionErasureStore(host.Get<IScopeProvider>());
        Assert.Equal(FormOperationStatus.InvalidStoredDefinition, erases.Erase(queued.Access, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(independentLead.Id, Success(store.GetLead(queued.Access, independentLead.Id)).Id);
        Assert.Equal(independentContact.Id, Success(store.GetContact(queued.Access, independentContact.Id)).Id);
        Assert.Single(ReadSubmissions(queued.Attempt.FormId));
        Assert.Equal(1, CountAssociations(queued.Receipt.Id));
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute("UPDATE umbfyInqivoWorkflowLeadOrigin SET contactId = @0, leadId = @1 WHERE id = @2",
                origin.ContactId, origin.LeadId, origin.Id);
            scope.Complete();
        }
        Assert.Equal(FormOperationStatus.Success, erases.Erase(queued.Access, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Equal(independentLead.Id, Success(store.GetLead(queued.Access, independentLead.Id)).Id);
    }

    [Fact]
    public void WorkflowLead_ManualDeletionTombstonePreventsRecreation_AndErasesRemainingContact()
    {
        QueuedWorkflow queued = CreateLeadWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        var policy = Assert.IsType<WorkflowLeadPolicy>(WorkflowLeadPolicy.Read(LeadConfiguration(queued.Access.SiteRootKey), queued.Access.SiteRootKey));
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        Assert.Equal(WorkflowProcessResult.Advanced, engine.ProcessLead(lease, policy));
        var origin = Assert.IsType<InqivoWorkflowLeadOriginDto>(ReadOrigin(queued.Receipt.Id));
        var store = new NPocoLeadStore(host.Get<IScopeProvider>());
        Assert.Equal(FormOperationStatus.Success, store.DeleteLead(queued.Access, origin.LeadId, 1));
        Assert.Equal(WorkflowProcessResult.Completed, engine.ProcessLead(Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey)), policy));
        Assert.Equal(origin.Id, ReadOrigin(queued.Receipt.Id)!.Id);
        Assert.Empty(store.ListLeads(queued.Access, 1, 20, "", null).Items);
        Assert.Single(store.ListContacts(queued.Access, 1, 20, "").Items);
        Assert.Equal(FormOperationStatus.Success, new NPocoSubmissionErasureStore(host.Get<IScopeProvider>()).Erase(queued.Access, queued.Attempt.FormId, queued.Receipt.Id));
        Assert.Null(ReadOrigin(queued.Receipt.Id));
        Assert.Empty(store.ListContacts(queued.Access, 1, 20, "").Items);
    }

    [Fact]
    public void WorkflowLead_StaleClaimAndCheckpointFailure_RollBackAllBusinessWrites()
    {
        QueuedWorkflow queued = CreateLeadWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        var policy = Assert.IsType<WorkflowLeadPolicy>(WorkflowLeadPolicy.Read(LeadConfiguration(queued.Access.SiteRootKey), queued.Access.SiteRootKey));
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.ProcessLead(lease with { Token = Guid.NewGuid() }, policy));
        Guid foreign = Guid.NewGuid();
        var foreignPolicy = Assert.IsType<WorkflowLeadPolicy>(WorkflowLeadPolicy.Read(LeadConfiguration(foreign), foreign));
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.ProcessLead(lease, foreignPolicy));
        string trigger = "inqivoLeadCheckpoint" + Guid.NewGuid().ToString("N");
        using (IScope setup = host.Get<IScopeProvider>().CreateScope())
        {
            setup.Database.Execute(host.UsesSqlServer
                ? $"CREATE TRIGGER {trigger} ON umbfyInqivoWorkflowExecution AFTER UPDATE AS BEGIN IF EXISTS (SELECT 1 FROM inserted WHERE status = 0) THROW 51000, 'Synthetic checkpoint failure', 1; END"
                : $"CREATE TRIGGER {trigger} BEFORE UPDATE ON umbfyInqivoWorkflowExecution WHEN NEW.status = 0 BEGIN SELECT RAISE(ABORT, 'Synthetic checkpoint failure'); END");
            setup.Complete();
        }
        try
        {
            Assert.ThrowsAny<Exception>(() => engine.ProcessLead(lease, policy));
            Assert.Null(ReadOrigin(queued.Receipt.Id));
            var store = new NPocoLeadStore(host.Get<IScopeProvider>());
            Assert.Empty(store.ListLeads(queued.Access, 1, 20, "", null).Items);
            Assert.Empty(store.ListContacts(queued.Access, 1, 20, "").Items);
            Assert.Equal(0, CountAssociations(queued.Receipt.Id));
            Assert.Equal((int)WorkflowRunState.Running, ReadWorkflowExecution(queued.ExecutionId).Status);
        }
        finally
        {
            using IScope cleanup = host.Get<IScopeProvider>().CreateScope();
            cleanup.Database.Execute($"DROP TRIGGER {trigger}");
            cleanup.Complete();
        }
        clock.Advance(TimeSpan.FromSeconds(NPocoWorkflowExecutionEngine.LeaseSeconds + 1));
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.ProcessLead(lease, policy));
        Assert.Equal(WorkflowProcessResult.Advanced, engine.ProcessLead(Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey)), policy));
        Assert.NotNull(ReadOrigin(queued.Receipt.Id));
    }

    [Fact]
    public void WorkflowLead_ExistingManualAssociationIsNotOverwritten_AndErasedClaimCannotCreate()
    {
        QueuedWorkflow queued = CreateLeadWorkflow();
        var engine = NewEngine(queued, new ManualWorkflowClock(queued.Receipt.AcceptedUtc));
        var policy = Assert.IsType<WorkflowLeadPolicy>(WorkflowLeadPolicy.Read(LeadConfiguration(queued.Access.SiteRootKey), queued.Access.SiteRootKey));
        var store = new NPocoLeadStore(host.Get<IScopeProvider>());
        var independent = Success(store.CreateLead(queued.Access, "Manual"));
        Assert.Equal(FormOperationStatus.Success, store.LinkSubmission(queued.Access, independent.Id, queued.Attempt.FormId, queued.Receipt.Id));
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        Assert.Equal(WorkflowProcessResult.DeadLettered, engine.ProcessLead(lease, policy));
        Assert.Null(ReadOrigin(queued.Receipt.Id));
        Assert.Single(store.ListLeads(queued.Access, 1, 20, "", null).Items);
        Assert.Equal(1, CountAssociations(queued.Receipt.Id));

        QueuedWorkflow erased = CreateLeadWorkflow();
        var otherEngine = NewEngine(erased, new ManualWorkflowClock(erased.Receipt.AcceptedUtc));
        var otherPolicy = Assert.IsType<WorkflowLeadPolicy>(WorkflowLeadPolicy.Read(LeadConfiguration(erased.Access.SiteRootKey), erased.Access.SiteRootKey));
        var otherLease = Assert.IsType<WorkflowLease>(otherEngine.TryClaimDue(erased.Access.SiteRootKey));
        Assert.Equal(FormOperationStatus.Success, new NPocoSubmissionErasureStore(host.Get<IScopeProvider>()).Erase(erased.Access, erased.Attempt.FormId, erased.Receipt.Id));
        Assert.Equal(WorkflowProcessResult.LeaseLost, otherEngine.ProcessLead(otherLease, otherPolicy));
        Assert.Null(ReadOrigin(erased.Receipt.Id));
    }

    private static Microsoft.Extensions.Configuration.IConfigurationRoot LeadConfiguration(Guid root, bool enabled = true) =>
        new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{WorkflowProcessorSettings.Path}:Enabled"] = "true",
            [$"{WorkflowProcessorSettings.Path}:SiteRootKeys:0"] = root.ToString("D"),
            [$"{WorkflowLeadPolicy.Path}:{root:D}:Enabled"] = enabled.ToString(),
        }).Build();

    private InqivoWorkflowLeadOriginDto? ReadOrigin(Guid receipt)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        return WorkflowLeadOriginStore.BySubmission(scope, receipt);
    }

    private QueuedWorkflow CreateLeadWorkflow(Guid? root = null)
    {
        FormSiteAccess access = root is Guid key ? new(key, Guid.NewGuid()) : NewAccess();
        FormDefinition form = SubmissionDefinition();
        var email = new FormField(Guid.NewGuid(), FormFieldKind.Email, "Email", true, "", []);
        var phone = new FormField(Guid.NewGuid(), FormFieldKind.Telephone, "Phone", true, "", []);
        var message = new FormField(Guid.NewGuid(), FormFieldKind.LongText, "Message", true, "", []);
        form = form with { Fields = [.. form.Fields, email, phone, message] };
        SubmissionAttempt attempt = CreatePublishedAttempt(access, form) with
        {
            Fields = [.. SubmissionFields(form), new(email.Id, ["visitor@example.invalid"]), new(phone.Id, ["+44 123"]), new(message.Id, ["Not copied"])],
        };
        WorkflowFieldBinding[] bindings = [new("name", form.Fields[0].Id), new("email", email.Id), new("telephone", phone.Id), new("message", message.Id)];
        var definition = new WorkflowDefinition([new(Guid.NewGuid(), WorkflowLeadPolicy.Alias, bindings), new(Guid.NewGuid(), WorkflowLeadPolicy.Alias, bindings)]);
        var catalog = new WorkflowActionCatalog([new CreateLeadWorkflowDescriptor(), new TestWorkflowProvider()]);
        var configurations = new NPocoWorkflowConfigurationStore(host.Get<IScopeProvider>(), catalog);
        WorkflowVersionSummary version = Success(configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 0, definition, FullWorkflowLicence));
        var accepts = new NPocoSubmissionStore(host.Get<IScopeProvider>(), catalog);
        SubmissionReceipt receipt = Assert.IsType<SubmissionReceipt>(accepts.Accept(new(access.SiteRootKey), attempt).Receipt);
        Guid executionId = AssertQueuedWorkflow(receipt, version.Id, definition);
        return new(access, attempt, definition, version, receipt, executionId, catalog);
    }

    private sealed record QueuedWorkflow(FormSiteAccess Access, SubmissionAttempt Attempt, WorkflowDefinition Definition,
        WorkflowVersionSummary Version, SubmissionReceipt Receipt, Guid ExecutionId, WorkflowActionCatalog Catalog);

    private QueuedWorkflow CreateQueuedWorkflow(Guid? siteRootKey = null, string providerAlias = "test-action")
    {
        FormSiteAccess access = siteRootKey is Guid key ? new(key, Guid.NewGuid()) : NewAccess();
        FormDefinition form = SubmissionDefinition();
        SubmissionAttempt attempt = CreatePublishedAttempt(access, form);
        WorkflowDefinition definition = TestWorkflow(form, providerAlias);
        WorkflowActionCatalog catalog = TestWorkflowCatalog(providerAlias);
        var configurations = new NPocoWorkflowConfigurationStore(host.Get<IScopeProvider>(), catalog);
        WorkflowVersionSummary version = Success(configurations.Publish(access, attempt.FormId, attempt.FormVersionId, 0, definition, FullWorkflowLicence));
        var accepts = new NPocoSubmissionStore(host.Get<IScopeProvider>(), catalog);
        SubmissionReceipt receipt = Assert.IsType<SubmissionReceipt>(accepts.Accept(new(access.SiteRootKey), attempt).Receipt);
        Guid executionId = AssertQueuedWorkflow(receipt, version.Id, definition);
        return new(access, attempt, definition, version, receipt, executionId, catalog);
    }

    private NPocoWorkflowExecutionEngine NewEngine(QueuedWorkflow queued, TimeProvider clock) =>
        new(host.Get<IScopeProvider>(), queued.Catalog, clock);

    private sealed class WorkerEntitlements(bool pro) : IInqivoEntitlements
    {
        public bool Pro { get; set; } = pro;
        public Queue<bool> Decisions { get; } = new();
        public int Calls { get; private set; }

        public Task<InqivoEntitlementSnapshot> GetAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            bool granted = Decisions.Count > 0 ? Decisions.Dequeue() : Pro;
            return Task.FromResult(InqivoEntitlementSnapshot.Resolve(granted, null, DateTimeOffset.UtcNow));
        }
    }

    [Fact]
    public void Worker_FencedLicenceLossDefersOnlyTheUnstartedAttempt()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        // A real earlier retry remains recorded; only the second unstarted claim is refunded.
        Assert.Equal(WorkflowProcessResult.RetryScheduled, engine.ProcessNext(queued.Access.SiteRootKey, _ => WorkflowStepOutcome.RetryableFailure));
        clock.Advance(TimeSpan.FromSeconds(31));
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        Assert.Equal(2, lease.Attempt);
        Assert.Equal(WorkflowProcessResult.NoWork, engine.ProcessClaim(lease,
            _ => throw new InvalidOperationException("An unlicensed executor must not run."), () => false));
        var execution = ReadWorkflowExecution(queued.ExecutionId);
        Assert.Equal((int)WorkflowRunState.Pending, execution.Status);
        Assert.Equal(1, execution.AttemptCount);
        Assert.Equal((int)WorkflowFailureCode.Retryable, execution.FailureCode);
        Assert.Equal(1, ReadWorkflowSteps(queued.ExecutionId)[0].AttemptCount);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId)!.LeaseToken);
        Assert.Equal(WorkflowProcessResult.LeaseLost, engine.DeferUnstartedClaim(lease));
        Assert.Equal(WorkflowProcessResult.Advanced, engine.ProcessNext(queued.Access.SiteRootKey, _ => WorkflowStepOutcome.Succeeded));
        Assert.Equal(WorkflowProcessResult.Completed, engine.ProcessNext(queued.Access.SiteRootKey, _ => WorkflowStepOutcome.Succeeded));
    }

    private sealed class ManualWorkflowClock(DateTime initial) : TimeProvider
    {
        private DateTimeOffset now = new(initial);
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan elapsed) => now = now.Add(elapsed);
    }

    private InqivoWorkflowExecutionDto ReadWorkflowExecution(Guid executionId)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        return Assert.Single(scope.Database.Fetch<InqivoWorkflowExecutionDto>(new Sql("SELECT * FROM umbfyInqivoWorkflowExecution WHERE id = @0", executionId)));
    }

    private InqivoWorkflowOutboxDto? ReadWorkflowQueue(Guid executionId)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        return scope.Database.FirstOrDefault<InqivoWorkflowOutboxDto>(new Sql("SELECT * FROM umbfyInqivoWorkflowOutbox WHERE executionId = @0", executionId));
    }

    private List<InqivoWorkflowStepDto> ReadWorkflowSteps(Guid executionId)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        return scope.Database.Fetch<InqivoWorkflowStepDto>(new Sql("SELECT * FROM umbfyInqivoWorkflowStep WHERE executionId = @0 ORDER BY stepNumber", executionId));
    }

    private static WorkflowDefinition TestWorkflow(FormDefinition form, string providerAlias = "test-action") => new(
    [
        new(Guid.NewGuid(), providerAlias, [new("name", form.Fields[0].Id)]),
        new(Guid.NewGuid(), providerAlias, [new("name", form.Fields[0].Id)]),
    ]);

    private static WorkflowActionCatalog TestWorkflowCatalog(string providerAlias = "test-action") => new([new TestWorkflowProvider(providerAlias)]);

    private sealed class TestWorkflowProvider(string providerAlias = "test-action") : IWorkflowActionProvider
    {
        public WorkflowActionDescriptor Descriptor => new(providerAlias, [new("name", true, [FormFieldKind.ShortText])]);
    }

    private sealed class RecordingMetadataExecutor(string providerAlias) : IWorkflowMetadataExecutor
    {
        public string ProviderAlias => providerAlias;
        public List<WorkflowStepContext> Calls { get; } = [];
        public WorkflowStepOutcome Execute(WorkflowStepContext context)
        {
            Calls.Add(context);
            return WorkflowStepOutcome.Succeeded;
        }
    }

    private Guid AssertQueuedWorkflow(SubmissionReceipt receipt, Guid versionId, WorkflowDefinition definition)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        var execution = Assert.Single(scope.Database.Fetch<InqivoWorkflowExecutionDto>(new Sql(
            "SELECT * FROM umbfyInqivoWorkflowExecution WHERE submissionId = @0", receipt.Id)));
        Assert.Equal(versionId, execution.WorkflowVersionId);
        Assert.Equal(0, execution.Status);
        Assert.Equal(0, execution.AttemptCount);
        Assert.Equal(receipt.AcceptedUtc, execution.CreatedUtc);
        Assert.Null(execution.CompletedUtc);
        Assert.Null(execution.FailureCode);
        var queue = Assert.Single(scope.Database.Fetch<InqivoWorkflowOutboxDto>(new Sql(
            "SELECT * FROM umbfyInqivoWorkflowOutbox WHERE executionId = @0", execution.Id)));
        Assert.Equal(receipt.AcceptedUtc, queue.AvailableUtc);
        Assert.Null(queue.LeaseToken);
        Assert.Null(queue.LeaseExpiresUtc);
        var steps = scope.Database.Fetch<InqivoWorkflowStepDto>(new Sql(
            "SELECT * FROM umbfyInqivoWorkflowStep WHERE executionId = @0 ORDER BY stepNumber", execution.Id));
        Assert.Equal(definition.Actions.Select(action => action.Id), steps.Select(step => step.ActionId));
        Assert.Equal(Enumerable.Range(1, definition.Actions.Count), steps.Select(step => step.StepNumber));
        Assert.All(steps, step =>
        {
            Assert.Equal(0, step.Status);
            Assert.Equal(0, step.AttemptCount);
            Assert.Null(step.CompletedUtc);
            Assert.Null(step.FailureCode);
        });
        return execution.Id;
    }

    private SubmissionAttempt CreatePublishedAttempt(FormSiteAccess access, FormDefinition definition)
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore forms = services.ServiceProvider.GetRequiredService<IFormStore>();
        Guid id = Success(forms.Create(access, "Inquiry", definition)).Summary.Id;
        _ = Success(forms.Publish(access, id, 1));
        return new(id, Success(forms.GetVersion(access, id, 1)).Summary.Id, Guid.NewGuid(), SubmissionFields(definition));
    }

    private static FormDefinition SubmissionDefinition() => FormDefinition.Empty() with
    {
        Fields =
        [
            new(Guid.NewGuid(), FormFieldKind.ShortText, "Name", true, "", []),
            new(Guid.NewGuid(), FormFieldKind.Consent, "Original consent wording", true, "Explanation", []),
        ],
    };

    private static SubmissionFieldInput[] SubmissionFields(FormDefinition definition, string name = "Sample") =>
        [new(definition.Fields[0].Id, [name]), new(definition.Fields[1].Id, ["true"])];

    private List<InqivoSubmissionDto> ReadSubmissions(Guid formId)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        return scope.Database.Fetch<InqivoSubmissionDto>(new Sql("SELECT * FROM umbfyInqivoSubmission WHERE formId = @0", formId));
    }

    private List<InqivoConsentDto> ReadConsents(Guid submissionId)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        return scope.Database.Fetch<InqivoConsentDto>(new Sql("SELECT * FROM umbfyInqivoConsent WHERE submissionId = @0", submissionId));
    }

    private static InqivoWorkflowVersionDto NewWorkflowVersion(Guid formId, Guid publicationId) => new()
    {
        Id = Guid.NewGuid(), FormId = formId, FormVersionId = publicationId, VersionNumber = 1,
        DefinitionJson = "{\"actions\":[{}]}", PublishedUtc = DateTime.UtcNow, PublishedBy = Guid.NewGuid(),
    };

    private static InqivoWorkflowExecutionDto NewWorkflowExecution(Guid submissionId, Guid versionId) => new()
    {
        Id = Guid.NewGuid(), SubmissionId = submissionId, WorkflowVersionId = versionId,
        CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow,
    };

    // Seed only synthetic rows through the persistence mappings. These synthetic rows exercise schema and erasure independently of the validated enqueue path.
    private (Guid ExecutionId, Guid QueueId, Guid ActionId) InsertWorkflowRecords(Guid submissionId, Guid versionId)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope();
        var execution = NewWorkflowExecution(submissionId, versionId);
        scope.Database.Insert(execution);
        var queue = new InqivoWorkflowOutboxDto
        {
            Id = Guid.NewGuid(), ExecutionId = execution.Id, AvailableUtc = DateTime.UtcNow,
        };
        scope.Database.Insert(queue);
        var step = new InqivoWorkflowStepDto
        {
            Id = Guid.NewGuid(), ExecutionId = execution.Id, ActionId = Guid.NewGuid(), StepNumber = 1,
            UpdatedUtc = DateTime.UtcNow,
        };
        scope.Database.Insert(step);
        scope.Complete();
        return (execution.Id, queue.Id, step.ActionId);
    }

    private void AssertNoWorkflowExecution(Guid submissionId)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(0, scope.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowExecution WHERE submissionId = @0", submissionId));
    }

    private void AssertWorkflowRecords(Guid executionId, int count)
    {
        using IScope scope = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(count, scope.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowExecution WHERE id = @0", executionId));
        Assert.Equal(count, scope.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowOutbox WHERE executionId = @0", executionId));
        Assert.Equal(count, scope.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowStep WHERE executionId = @0", executionId));
    }

    private static InqivoSubmissionDto NewSubmission(InqivoFormDto form, InqivoFormVersionDto version) => new()
    {
        Id = Guid.NewGuid(), SiteRootKey = form.SiteRootKey, FormId = form.Id, FormVersionId = version.Id,
        IdempotencyKey = Guid.NewGuid(), ValuesSchemaVersion = 1, ValuesJson = "[]", AcceptedUtc = DateTime.UtcNow,
    };

    private async Task<IUser> CreateEditorAsync(int rootId, bool hasSection, bool canBrowse,
        bool canUpdate = false, bool canCreate = false, bool hasContentSection = true)
    {
        string unique = Guid.NewGuid().ToString("N");
        string email = unique + "@example.invalid";
        var permissions = new HashSet<string>();
        if (canBrowse) permissions.Add(ActionBrowse.ActionLetter);
        if (canUpdate) permissions.Add(ActionUpdate.ActionLetter);
        if (canCreate) permissions.Add(ActionNew.ActionLetter);
        var group = new UserGroup(host.Get<IShortStringHelper>())
        {
            Key = Guid.NewGuid(),
            Name = "Inqivo test editor " + unique,
            Alias = "inqivoEditor" + unique,
            StartContentId = rootId,
            Permissions = permissions,
            HasAccessToAllLanguages = true,
        };
        if (hasContentSection) group.AddAllowedSection(Constants.Applications.Content);
        if (hasSection)
            group.AddAllowedSection(InqivoConstants.SectionAlias);

        using (ICoreScope scope = host.Get<ICoreScopeProvider>().CreateCoreScope())
        {
            scope.EagerWriteLock(Constants.Locks.KeyValues);
            var createdGroup = await host.Get<IUserGroupService>().CreateAsync(group, Constants.Security.SuperUserKey);
            Assert.True(createdGroup.Success, createdGroup.Status.ToString());
            var createdUser = await host.Get<IUserService>().CreateAsync(Constants.Security.SuperUserKey,
                new UserCreateModel
                {
                    Email = email, UserName = email, Name = "Inqivo test editor", Kind = UserKind.Default,
                    UserGroupKeys = new HashSet<Guid> { group.Key },
                }, approveUser: true);
            Assert.True(createdUser.Success, createdUser.Status.ToString());
            scope.Complete();
        }

        return host.Get<IUserService>().GetByEmail(email)!;
    }


    [Fact]
    public async Task WorkflowDesigner_IsScopedAndBoundToCurrentPublication_WithIndependentManageGrant()
    {
        using IServiceScope services = host.Services.CreateScope();
        IFormStore forms = services.ServiceProvider.GetRequiredService<IFormStore>();
        FormSiteAccess access = NewAccess();
        FormDefinition definition = SubmissionDefinition();
        var email = new FormField(Guid.NewGuid(), FormFieldKind.Email, "Email", true, "", []);
        definition = definition with { Fields = [.. definition.Fields, email] };
        Guid formId = Success(forms.Create(access, "Workflow designer", definition)).Summary.Id;
        var catalog = new WorkflowActionCatalog([new ConfirmationEmailWorkflowDescriptor(), new CreateLeadWorkflowDescriptor()]);
        var store = new NPocoWorkflowConfigurationStore(host.Get<IScopeProvider>(), catalog);
        var grants = new DesignerGrants { View = access };
        var service = new WorkflowManagement(grants, store, new WorkerEntitlements(pro: true));
        var initial = Success(await service.GetAsync(access.SiteRootKey, formId, default));
        Assert.False(initial.CanManage);
        Assert.Null(initial.Snapshot.FormVersionId);
        Assert.Empty(initial.Snapshot.Fields);
        Assert.Equal(2, initial.Snapshot.Providers.Count);
        _ = Success(forms.Publish(access, formId, 1));
        Guid publication = Success(forms.GetVersion(access, formId, 1)).Summary.Id;
        var configuration = new WorkflowDefinition([
            new(Guid.NewGuid(), "create-lead", [new("name", definition.Fields[0].Id)]),
            new(Guid.NewGuid(), "confirmation-email", [new("recipient", email.Id)]),
        ]);
        Assert.Equal(FormOperationStatus.Forbidden, (await service.PublishAsync(access.SiteRootKey, formId, publication, 0, configuration, default)).Status);
        grants.Manage = access;
        Assert.True(Success(await service.GetAsync(access.SiteRootKey, formId, default)).CanManage);
        Assert.Equal(FormOperationStatus.Forbidden, (await service.GetAsync(Guid.NewGuid(), formId, default)).Status);
        Assert.Equal(FormOperationStatus.NotFound, (await service.GetAsync(access.SiteRootKey, Guid.NewGuid(), default)).Status);
        var unsafeMapping = new WorkflowDefinition([new(Guid.NewGuid(), "confirmation-email", [new("recipient", definition.Fields[0].Id)])]);
        Assert.Equal(FormOperationStatus.Invalid, (await service.PublishAsync(access.SiteRootKey, formId, publication, 0, unsafeMapping, default)).Status);
        Assert.Equal(FormOperationStatus.Conflict, (await service.PublishAsync(access.SiteRootKey, formId, Guid.NewGuid(), 0, configuration, default)).Status);
        Assert.Equal(1, Success(await service.PublishAsync(access.SiteRootKey, formId, publication, 0, configuration, default)).VersionNumber);
        var active = Success(await service.GetAsync(access.SiteRootKey, formId, default)).Snapshot;
        Assert.True(active.HasCurrentConfiguration);
        Assert.Equal(configuration.Actions.Select(action => action.Id).ToArray(), active.Definition.Actions.Select(action => action.Id).ToArray());
        Assert.Equal(FormOperationStatus.Conflict, (await service.PublishAsync(access.SiteRootKey, formId, publication, 0, configuration, default)).Status);
        Assert.Equal(2, Success(await service.PublishAsync(access.SiteRootKey, formId, publication, 1, new([]), default)).VersionNumber);
        Assert.Empty(Success(await service.GetAsync(access.SiteRootKey, formId, default)).Snapshot.Definition.Actions);
        _ = Success(forms.SaveDraft(access, formId, 2, "Updated", definition));
        _ = Success(forms.Publish(access, formId, 3));
        var newer = Success(await service.GetAsync(access.SiteRootKey, formId, default)).Snapshot;
        Assert.False(newer.HasCurrentConfiguration);
        Assert.Equal(2, newer.LatestWorkflowVersion);
        Assert.Empty(newer.Definition.Actions);
        Assert.Equal(FormOperationStatus.Conflict, (await service.PublishAsync(access.SiteRootKey, formId, publication, 2, configuration, default)).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.GetDesigner(NewAccess(), formId, FullWorkflowVisibility).Status);
    }

    [Fact]
    public void WorkflowPublishRequest_RejectsDuplicateUnknownAndMissingProperties()
    {
        Guid version = Guid.NewGuid();
        string valid = $$"""{"formVersionId":"{{version}}","expectedWorkflowVersion":0,"actions":[]}""";
        using var good = System.Text.Json.JsonDocument.Parse(valid);
        Assert.True(UMBFY.Umbraco.Inqivo.Api.Management.WorkflowManagementMapper.TryParse(good.RootElement, out _, out _));
        foreach (string invalid in new[]
        {
            valid.Replace("\"actions\":[]", "\"actions\":[],\"actions\":[]"),
            valid.Replace("\"actions\":[]", "\"actions\":[],\"destination\":\"secret\""),
            valid.Replace(",\"actions\":[]", ""),
            valid.Replace("\"actions\":[]", "\"actions\":[null]"),
        })
        {
            using var body = System.Text.Json.JsonDocument.Parse(invalid);
            Assert.False(UMBFY.Umbraco.Inqivo.Api.Management.WorkflowManagementMapper.TryParse(body.RootElement, out _, out _));
        }
    }


    [Fact]
    public async Task WorkflowDiagnostics_IsFormScopedReadOnlyRedactedAndErasureAware()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        QueuedWorkflow foreign = CreateQueuedWorkflow();
        Guid formId = queued.Attempt.FormId;
        var store = new NPocoWorkflowDiagnosticsStore(host.Get<IScopeProvider>(), queued.Catalog);
        var grants = new DiagnosticsGrant();
        var service = new WorkflowDiagnostics(grants, store, new WorkerEntitlements(pro: true));
        Assert.Equal(FormOperationStatus.Forbidden, (await service.ListAsync(queued.Access.SiteRootKey, formId, new(), default)).Status);
        grants.Access = queued.Access;
        Assert.Equal(FormOperationStatus.Forbidden, (await service.DetailAsync(foreign.Access.SiteRootKey, formId, queued.ExecutionId, default)).Status);
        Assert.Equal(FormOperationStatus.Invalid, (await service.ListAsync(queued.Access.SiteRootKey, formId, new(PageSize: 101), default)).Status);
        Assert.Equal(FormOperationStatus.Invalid, (await service.ListAsync(queued.Access.SiteRootKey, formId, new(State: (WorkflowRunState)99), default)).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.List(queued.Access, foreign.Attempt.FormId, new(), FullWorkflowVisibility).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.Detail(queued.Access, formId, foreign.ExecutionId, FullWorkflowVisibility).Status);
        Assert.Equal(FormOperationStatus.NotFound, store.Detail(foreign.Access, formId, queued.ExecutionId, FullWorkflowVisibility).Status);

        WorkflowExecutionSummary pending = Assert.Single(Success(await service.ListAsync(queued.Access.SiteRootKey, formId, new(), default)).Items);
        Assert.Equal(queued.ExecutionId, pending.Id);
        Assert.Equal(WorkflowRunState.Pending, pending.State);
        Assert.Equal(0, pending.AttemptCount);
        Assert.Empty(Success(store.List(queued.Access, formId, new(State: WorkflowRunState.Succeeded), FullWorkflowVisibility)).Items);
        Assert.Empty(Success(store.List(queued.Access, formId, new(ExecutionId: Guid.NewGuid()), FullWorkflowVisibility)).Items);
        Assert.Equal(queued.ExecutionId, Assert.Single(Success(store.List(queued.Access, formId, new(ExecutionId: queued.ExecutionId), FullWorkflowVisibility)).Items).Id);
        Assert.Empty(Success(store.List(queued.Access, formId, new(Page: 2, PageSize: 1), FullWorkflowVisibility)).Items);
        Assert.Empty(Success(store.List(queued.Access, formId, new(From: DateOnly.FromDateTime(queued.Receipt.AcceptedUtc).AddDays(1)), FullWorkflowVisibility)).Items);
        Assert.Equal(2, Success(store.Detail(queued.Access, formId, queued.ExecutionId, FullWorkflowVisibility)).Steps.Count);

        var clock = new ManualWorkflowClock(queued.Receipt.AcceptedUtc);
        var engine = NewEngine(queued, clock);
        WorkflowLease lease = Assert.IsType<WorkflowLease>(engine.TryClaimDue(queued.Access.SiteRootKey));
        WorkflowExecutionDetail running = Success(store.Detail(queued.Access, formId, queued.ExecutionId, FullWorkflowVisibility));
        Assert.Equal(WorkflowRunState.Running, running.Execution.State);
        Assert.Equal(1, running.Execution.AttemptCount);
        Assert.True(running.ConfigurationAvailable);
        Assert.Equal("test-action", running.Steps[0].ProviderAlias);
        Assert.Equal(WorkflowRunState.Running, running.Steps[0].State);
        string json = System.Text.Json.JsonSerializer.Serialize(UMBFY.Umbraco.Inqivo.Api.Management.WorkflowExecutionMapper.Detail(running));
        Assert.DoesNotContain(queued.Receipt.Id.ToString(), json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(lease.Token.ToString(), json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SubmissionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DefinitionJson", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Bindings", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Sample", json, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(WorkflowProcessResult.RetryScheduled, engine.ProcessClaim(lease, _ => WorkflowStepOutcome.RetryableFailure));
        WorkflowExecutionDetail retry = Success(store.Detail(queued.Access, formId, queued.ExecutionId, FullWorkflowVisibility));
        Assert.Equal(WorkflowRunState.Pending, retry.Execution.State);
        Assert.Equal(WorkflowFailureCode.Retryable, retry.Execution.FailureCode);
        clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(WorkflowProcessResult.DeadLettered, engine.ProcessNext(queued.Access.SiteRootKey, _ => WorkflowStepOutcome.PermanentFailure));
        WorkflowExecutionDetail terminal = Success(store.Detail(queued.Access, formId, queued.ExecutionId, FullWorkflowVisibility));
        Assert.Equal(WorkflowRunState.DeadLettered, terminal.Execution.State);
        Assert.Equal(WorkflowFailureCode.Permanent, terminal.Execution.FailureCode);
        Assert.NotNull(terminal.Execution.CompletedUtc);
        Assert.Equal(WorkflowRunState.DeadLettered, terminal.Steps[0].State);
        Assert.Equal(WorkflowRunState.Pending, terminal.Steps[1].State);
        Assert.Null(ReadWorkflowQueue(queued.ExecutionId));

        using IServiceScope services = host.Services.CreateScope();
        IFormStore forms = services.ServiceProvider.GetRequiredService<IFormStore>();
        _ = Success(forms.Publish(queued.Access, formId, 2));
        _ = Success(forms.Archive(queued.Access, formId, 3));
        WorkflowExecutionDetail historical = Success(store.Detail(queued.Access, formId, queued.ExecutionId, FullWorkflowVisibility));
        Assert.Equal(1, historical.Execution.FormVersionNumber);
        Assert.Equal(1, historical.Execution.WorkflowVersionNumber);
        Assert.True(historical.ConfigurationAvailable);
        // A corrupt cross-form version reference must not be exposed by list or detail, even though both FKs exist.
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute("UPDATE umbfyInqivoWorkflowExecution SET workflowVersionId = @0 WHERE id = @1", foreign.Version.Id, queued.ExecutionId);
            scope.Complete();
        }
        Assert.Empty(Success(store.List(queued.Access, formId, new(), FullWorkflowVisibility)).Items);
        Assert.Equal(FormOperationStatus.NotFound, store.Detail(queued.Access, formId, queued.ExecutionId, FullWorkflowVisibility).Status);
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute("UPDATE umbfyInqivoWorkflowExecution SET workflowVersionId = @0 WHERE id = @1", queued.Version.Id, queued.ExecutionId);
            scope.Complete();
        }

        var erases = new NPocoSubmissionErasureStore(host.Get<IScopeProvider>());
        Assert.Equal(FormOperationStatus.Success, erases.Erase(queued.Access, formId, queued.Receipt.Id));
        Assert.Empty(Success(store.List(queued.Access, formId, new(), FullWorkflowVisibility)).Items);
        Assert.Equal(FormOperationStatus.NotFound, store.Detail(queued.Access, formId, queued.ExecutionId, FullWorkflowVisibility).Status);
        Assert.Equal(foreign.ExecutionId, Assert.Single(Success(store.List(foreign.Access, foreign.Attempt.FormId, new(), FullWorkflowVisibility)).Items).Id);
    }

    [Fact]
    public void WorkflowDiagnostics_RedactsInvalidHistoricalConfigurationAndReportsSuccess()
    {
        QueuedWorkflow queued = CreateQueuedWorkflow();
        var store = new NPocoWorkflowDiagnosticsStore(host.Get<IScopeProvider>(), queued.Catalog);
        var engine = NewEngine(queued, new ManualWorkflowClock(queued.Receipt.AcceptedUtc));
        Assert.Equal(WorkflowProcessResult.Advanced, engine.ProcessNext(queued.Access.SiteRootKey, _ => WorkflowStepOutcome.Succeeded));
        Assert.Equal(WorkflowProcessResult.Completed, engine.ProcessNext(queued.Access.SiteRootKey, _ => WorkflowStepOutcome.Succeeded));
        Assert.Equal(WorkflowRunState.Succeeded, Success(store.Detail(queued.Access, queued.Attempt.FormId, queued.ExecutionId, FullWorkflowVisibility)).Execution.State);
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute("UPDATE umbfyInqivoWorkflowVersion SET definitionJson = @0 WHERE id = @1", "corrupt-private-text", queued.Version.Id);
            scope.Complete();
        }
        WorkflowExecutionDetail result = Success(store.Detail(queued.Access, queued.Attempt.FormId, queued.ExecutionId, FullWorkflowVisibility));
        Assert.False(result.ConfigurationAvailable);
        Assert.All(result.Steps, step => Assert.Null(step.ProviderAlias));
        Assert.Equal(WorkflowRunState.Succeeded, result.Execution.State);
        string json = System.Text.Json.JsonSerializer.Serialize(UMBFY.Umbraco.Inqivo.Api.Management.WorkflowExecutionMapper.Detail(result));
        Assert.DoesNotContain("corrupt-private-text", json, StringComparison.Ordinal);
    }

    private sealed class DiagnosticsGrant : IWorkflowDiagnosticsAccessResolver
    {
        public FormSiteAccess? Access { get; set; }
        public Task<FormSiteAccess?> ResolveAsync(Guid root, CancellationToken ct) => Task.FromResult(Access);
    }

    private sealed class DesignerGrants : IWorkflowAccessResolver
    {
        public FormSiteAccess? View { get; set; }
        public FormSiteAccess? Manage { get; set; }
        public Task<FormSiteAccess?> ResolveViewAsync(Guid root, CancellationToken ct) => Task.FromResult(View);
        public Task<FormSiteAccess?> ResolveManageAsync(Guid root, CancellationToken ct) => Task.FromResult(View == Manage ? Manage : null);
    }

    private sealed class TestSecurityAccessor(IUser user) : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; set; } = new TestSecurity(user);
    }

    private sealed class TestSecurity(IUser? user) : IBackOfficeSecurity
    {
        public IUser? CurrentUser => user;
        public bool IsAuthenticated() => user is not null;
        public bool UserHasSectionAccess(string section, IUser userObject) =>
            userObject.AllowedSections.Contains(section, StringComparer.OrdinalIgnoreCase);
    }

    private static T Success<T>(FormResult<T> result) where T : class
    {
        Assert.Equal(FormOperationStatus.Success, result.Status);
        return Assert.IsType<T>(result.Value);
    }

    private static FormSiteAccess NewAccess() => new(Guid.NewGuid(), Guid.NewGuid());

    private sealed class TestExportResolver(FormSiteAccess access) : ISubmissionExportAccessResolver
    {
        public Task<FormSiteAccess?> ResolveExportAsync(Guid root, CancellationToken ct) =>
            Task.FromResult<FormSiteAccess?>(root == access.SiteRootKey ? access : null);
    }

    private sealed class TestResolver(FormSiteAccess? access) : IFormSiteAccessResolver
    {
        public FormSiteAccess? Access { get; set; } = access;
        public Task<FormSiteAccess?> ResolveAsync(Guid siteRootKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(Access);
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
