using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using UMBFY.Umbraco.Inqivo.Persistence.Leads;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Submissions;

internal sealed class NPocoSubmissionErasureStore(IScopeProvider scopeProvider) : ISubmissionErasureStore
{
    private const string Forms = InqivoPersistenceConstants.FormTableName;
    private const string Versions = InqivoPersistenceConstants.FormVersionTableName;
    private const string Submissions = InqivoPersistenceConstants.SubmissionTableName;
    private const string Consents = InqivoPersistenceConstants.ConsentTableName;
    private const string Erasures = InqivoPersistenceConstants.ErasureTableName;
    private const string WorkflowExecutions = InqivoPersistenceConstants.WorkflowExecutionTableName;
    private const string WorkflowOutbox = InqivoPersistenceConstants.WorkflowOutboxTableName;
    private const string LeadSubmissions = InqivoPersistenceConstants.LeadSubmissionTableName;
    private const string WorkflowSteps = InqivoPersistenceConstants.WorkflowStepTableName;

    public FormOperationStatus Erase(FormSiteAccess access, Guid formId, Guid submissionId)
    {
        CheckAccess(access);
        if (formId == Guid.Empty || submissionId == Guid.Empty)
            return FormOperationStatus.Invalid;

        using (IScope scope = scopeProvider.CreateScope())
        {
            // Same form-row write fence as acceptance/publish/archive; start the writer before reading
            // on SQLite and serialize acceptance/replay and deletion on SQL Server. Archived forms are valid.
            int locked = scope.Database.Execute($"UPDATE {Forms} SET revision = revision WHERE id = @0 AND siteRootKey = @1",
                formId, access.SiteRootKey);
            if (locked != 1)
                return FormOperationStatus.NotFound;

            // Select only what is needed for authorization/anti-replay, even for damaged payloads.
            var row = scope.Database.FirstOrDefault<ErasureSelector>(new Sql($@"SELECT s.id AS Id, s.idempotencyKey AS IdempotencyKey
FROM {Submissions} s
INNER JOIN {Forms} f ON f.id = s.formId AND f.siteRootKey = s.siteRootKey
INNER JOIN {Versions} v ON v.id = s.formVersionId AND v.formId = s.formId
WHERE s.siteRootKey = @0 AND s.formId = @1 AND s.id = @2", access.SiteRootKey, formId, submissionId));
            if (row is null)
                return FormOperationStatus.NotFound;
            if (row.IdempotencyKey == Guid.Empty)
                return FormOperationStatus.InvalidStoredDefinition;

            string fingerprint = SubmissionReplayFingerprint.Create(access.SiteRootKey, formId, row.IdempotencyKey);
            // The verified submission owns its execution. Delete dependent queue and checkpoint rows
            // before the execution and submission, inside the same form fence and audit transaction.
            // The internal execution engine takes this same form fence before claiming or checkpointing.
            // Erasing a claimed submission removes its lease; a stale claim cannot invoke or advance work.
            scope.Database.Execute($"DELETE FROM {WorkflowOutbox} WHERE executionId IN (SELECT id FROM {WorkflowExecutions} WHERE submissionId = @0)", submissionId);
            scope.Database.Execute($"DELETE FROM {WorkflowSteps} WHERE executionId IN (SELECT id FROM {WorkflowExecutions} WHERE submissionId = @0)", submissionId);
            scope.Database.Execute($"DELETE FROM {WorkflowExecutions} WHERE submissionId = @0", submissionId);
            // Automatically generated records are source-owned and erased under the same fence.
            // Independently entered CRM records remain independent; only their association is erased.
            if (!WorkflowLeadOriginStore.Erase(scope, access.SiteRootKey, submissionId))
                return FormOperationStatus.InvalidStoredDefinition;
            scope.Database.Execute($"DELETE FROM {LeadSubmissions} WHERE submissionId = @0", submissionId);
            scope.Database.Execute($"DELETE FROM {Consents} WHERE submissionId = @0", submissionId);
            int deleted = scope.Database.Execute($"DELETE FROM {Submissions} WHERE siteRootKey = @0 AND formId = @1 AND id = @2",
                access.SiteRootKey, formId, submissionId);
            if (deleted != 1)
                return FormOperationStatus.InvalidStoredDefinition;

            DateTime now = DateTime.UtcNow;
            scope.Database.Insert(new InqivoSubmissionErasureDto
            {
                Id = Guid.NewGuid(),
                SiteRootKey = access.SiteRootKey,
                ActorKey = access.ActorKey,
                DeletedUtc = new DateTime(now.Ticks - now.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc),
                ReplayFingerprint = fingerprint,
            });
            // No partial erasure or audit on exception; disposing an incomplete scope rolls back all changes.
            scope.Complete();
        }
        return FormOperationStatus.Success;
    }

    public FormPage<ErasureHistoryItem> History(FormSiteAccess access, int page, int pageSize)
    {
        CheckAccess(access);
        if (page is < 1 or > 100_000 || pageSize is < 1 or > 100)
            throw new ArgumentException("Invalid history pagination.");
        using IScope scope = scopeProvider.CreateScope();
        var sql = new Sql($@"SELECT id AS Id, actorKey AS ActorKey, deletedUtc AS DeletedUtc
FROM {Erasures} WHERE siteRootKey = @0
ORDER BY deletedUtc DESC, id DESC", access.SiteRootKey);
        Page<ErasureHistoryRow> rows = scope.Database.Page<ErasureHistoryRow>(page, pageSize, sql);
        scope.Complete();
        return new(rows.TotalItems, rows.Items.Select(row => new ErasureHistoryItem(row.Id, row.ActorKey,
            DateTime.SpecifyKind(row.DeletedUtc, DateTimeKind.Utc))).ToArray());
    }

    private static void CheckAccess(FormSiteAccess access)
    {
        ArgumentNullException.ThrowIfNull(access);
        if (access.SiteRootKey == Guid.Empty || access.ActorKey == Guid.Empty)
            throw new ArgumentException("A verified site and actor are required.", nameof(access));
    }
}

internal sealed class ErasureSelector
{
    public Guid Id { get; set; }
    public Guid IdempotencyKey { get; set; }
}

internal sealed class ErasureHistoryRow
{
    public Guid Id { get; set; }
    public Guid ActorKey { get; set; }
    public DateTime DeletedUtc { get; set; }
}
