using NPoco;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Workflows;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Workflows;

/// <summary>Read-only, form-specific metadata projection. Never select visitor values, queue rows or lease tokens.</summary>
internal sealed class NPocoWorkflowDiagnosticsStore(IScopeProvider scopeProvider, WorkflowActionCatalog catalog) : IWorkflowDiagnosticsStore
{
    private const string Executions = InqivoPersistenceConstants.WorkflowExecutionTableName;
    private const string Steps = InqivoPersistenceConstants.WorkflowStepTableName;
    private const string Workflows = InqivoPersistenceConstants.WorkflowVersionTableName;
    private const string Submissions = InqivoPersistenceConstants.SubmissionTableName;
    private const string Forms = InqivoPersistenceConstants.FormTableName;
    private const string Versions = InqivoPersistenceConstants.FormVersionTableName;

    // Independent foreign keys do not prove that a workflow belongs to the submission's exact publication.
    // Constrain all relationships on every read, including historical/archived forms and detail steps.
    private static readonly string Parents = $@"INNER JOIN {Submissions} s ON s.id = e.submissionId
INNER JOIN {Forms} f ON f.id = s.formId AND f.siteRootKey = s.siteRootKey
INNER JOIN {Versions} v ON v.id = s.formVersionId AND v.formId = f.id
INNER JOIN {Workflows} w ON w.id = e.workflowVersionId AND w.formId = f.id AND w.formVersionId = v.id
WHERE f.siteRootKey = @0 AND f.id = @1";

    private static readonly string SummarySelect = $@"SELECT e.id AS Id, v.versionNumber AS FormVersionNumber,
w.versionNumber AS WorkflowVersionNumber, e.status AS Status, e.attemptCount AS AttemptCount,
e.createdUtc AS CreatedUtc, e.updatedUtc AS UpdatedUtc, e.completedUtc AS CompletedUtc, e.failureCode AS FailureCode
FROM {Executions} e {Parents}";

    public FormResult<FormPage<WorkflowExecutionSummary>> List(FormSiteAccess access, Guid formId, WorkflowExecutionQuery query)
    {
        CheckAccess(access);
        if (formId == Guid.Empty || !query.IsValid)
            return new(FormOperationStatus.Invalid);
        using IScope scope = scopeProvider.CreateScope();
        if (scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {Forms} WHERE id = @0 AND siteRootKey = @1", formId, access.SiteRootKey) != 1)
            return new(FormOperationStatus.NotFound);
        var sql = new Sql(SummarySelect, access.SiteRootKey, formId);
        if (query.State is WorkflowRunState state)
            sql.Append("AND e.status = @0", (int)state);
        if (query.ExecutionId is Guid id)
            sql.Append("AND e.id = @0", id);
        if (query.From is DateOnly from)
            sql.Append("AND e.createdUtc >= @0", from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        if (query.Before is DateOnly before)
            sql.Append("AND e.createdUtc < @0", before.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        sql.Append("ORDER BY e.createdUtc DESC, e.id DESC");
        Page<WorkflowExecutionListRow> page = scope.Database.Page<WorkflowExecutionListRow>(query.Page, query.PageSize, sql);
        var items = new List<WorkflowExecutionSummary>(page.Items.Count);
        foreach (WorkflowExecutionListRow row in page.Items)
        {
            WorkflowExecutionSummary? summary = Summary(row);
            if (summary is null)
                return new(FormOperationStatus.InvalidStoredDefinition);
            items.Add(summary);
        }
        scope.Complete();
        return new(FormOperationStatus.Success, new(page.TotalItems, items));
    }

    public FormResult<WorkflowExecutionDetail> Detail(FormSiteAccess access, Guid formId, Guid executionId)
    {
        CheckAccess(access);
        if (formId == Guid.Empty || executionId == Guid.Empty)
            return new(FormOperationStatus.Invalid);
        using IScope scope = scopeProvider.CreateScope();
        WorkflowExecutionListRow? row = ReadSummary(scope, access, formId, executionId);
        if (row is null)
            return new(FormOperationStatus.NotFound);
        WorkflowExecutionSummary? summary = Summary(row);
        if (summary is null)
            return new(FormOperationStatus.InvalidStoredDefinition);

        // Provider names can only come from the validated historical configuration and registered descriptor.
        // If it is unavailable, still show bounded checkpoint metadata with no arbitrary alias or stored text.
        InqivoWorkflowVersionDto? version = scope.Database.FirstOrDefault<InqivoWorkflowVersionDto>(new Sql(
            $"SELECT w.* FROM {Executions} e {Parents} AND e.id = @2", access.SiteRootKey, formId, executionId));
        InqivoFormVersionDto? publication = scope.Database.FirstOrDefault<InqivoFormVersionDto>(new Sql(
            $"SELECT v.* FROM {Executions} e {Parents} AND e.id = @2", access.SiteRootKey, formId, executionId));
        WorkflowDefinition? definition = null;
        bool configurationAvailable = publication is not null && version is not null
            && FormDefinitionCodec.TryRead(publication.SchemaVersion, publication.DefinitionJson, out FormDefinition? form)
            && form is not null && FormDefinitionValidator.Validate(publication.DisplayName, form, publishing: true).Count == 0
            && WorkflowDefinitionCodec.TryRead(version.SchemaVersion, version.DefinitionJson, form, catalog, out definition)
            && definition is not null;

        Page<InqivoWorkflowStepDto> page = scope.Database.Page<InqivoWorkflowStepDto>(1, WorkflowDefinitionCodec.MaxActions + 1,
            new Sql($@"SELECT st.* FROM {Steps} st INNER JOIN {Executions} e ON e.id = st.executionId
{Parents} AND e.id = @2 ORDER BY st.stepNumber", access.SiteRootKey, formId, executionId));
        // A concurrent erasure/checkpoint may invalidate the observed snapshot. Re-read before returning.
        WorkflowExecutionListRow? current = ReadSummary(scope, access, formId, executionId);
        if (current is null)
            return new(FormOperationStatus.NotFound);
        if (summary != Summary(current))
            return new(FormOperationStatus.Conflict);
        if (page.TotalItems > WorkflowDefinitionCodec.MaxActions || page.TotalItems != page.Items.Count)
            return new(FormOperationStatus.InvalidStoredDefinition);
        if (configurationAvailable && definition!.Actions.Count != page.Items.Count)
            configurationAvailable = false;

        var items = new List<WorkflowExecutionStep>(page.Items.Count);
        for (int index = 0; index < page.Items.Count; index++)
        {
            InqivoWorkflowStepDto step = page.Items[index];
            if (step.StepNumber != index + 1 || step.ExecutionId != executionId || step.ActionId == Guid.Empty
                || !ValidState(step.Status, step.AttemptCount, NPocoWorkflowExecutionEngine.MaxAttemptsPerStep, step.FailureCode))
                return new(FormOperationStatus.InvalidStoredDefinition);
            if (configurationAvailable && definition!.Actions[index].Id != step.ActionId)
                configurationAvailable = false;
        }
        foreach (InqivoWorkflowStepDto step in page.Items)
        {
            string? alias = configurationAvailable ? definition!.Actions[step.StepNumber - 1].ProviderAlias : null;
            items.Add(new(step.StepNumber, alias, (WorkflowRunState)step.Status, step.AttemptCount,
                Utc(step.UpdatedUtc), UtcNullable(step.CompletedUtc), Failure(step.FailureCode)));
        }
        scope.Complete();
        return new(FormOperationStatus.Success, new(summary, configurationAvailable, items));
    }

    private static WorkflowExecutionListRow? ReadSummary(IScope scope, FormSiteAccess access, Guid formId, Guid id) =>
        scope.Database.FirstOrDefault<WorkflowExecutionListRow>(new Sql(SummarySelect + " AND e.id = @2", access.SiteRootKey, formId, id));

    private static WorkflowExecutionSummary? Summary(WorkflowExecutionListRow row) =>
        row.Id == Guid.Empty || row.FormVersionNumber < 1 || row.WorkflowVersionNumber < 1
        || !ValidState(row.Status, row.AttemptCount, WorkflowDefinitionCodec.MaxActions * NPocoWorkflowExecutionEngine.MaxAttemptsPerStep, row.FailureCode)
        ? null : new(row.Id, row.FormVersionNumber, row.WorkflowVersionNumber, (WorkflowRunState)row.Status, row.AttemptCount,
            Utc(row.CreatedUtc), Utc(row.UpdatedUtc), UtcNullable(row.CompletedUtc), Failure(row.FailureCode));

    private static bool ValidState(int status, int attempts, int max, int? failure) =>
        Enum.IsDefined((WorkflowRunState)status) && attempts >= 0 && attempts <= max
        && (failure is null || Enum.IsDefined((WorkflowFailureCode)failure.Value));

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
    private static DateTime? UtcNullable(DateTime? value) => value is DateTime date ? Utc(date) : null;
    private static WorkflowFailureCode? Failure(int? value) => value is int code ? (WorkflowFailureCode)code : null;

    private static void CheckAccess(FormSiteAccess access)
    {
        ArgumentNullException.ThrowIfNull(access);
        if (access.SiteRootKey == Guid.Empty || access.ActorKey == Guid.Empty)
            throw new ArgumentException("A verified site and actor are required.", nameof(access));
    }
}

internal sealed class WorkflowExecutionListRow
{
    public Guid Id { get; set; }
    public int FormVersionNumber { get; set; }
    public int WorkflowVersionNumber { get; set; }
    public int Status { get; set; }
    public int AttemptCount { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public DateTime? CompletedUtc { get; set; }
    public int? FailureCode { get; set; }
}
