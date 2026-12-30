using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Security;

namespace UMBFY.Umbraco.Inqivo.Application.Workflows;

internal sealed record WorkflowExecutionQuery(int Page = 1, int PageSize = 25, WorkflowRunState? State = null,
    Guid? ExecutionId = null, DateOnly? From = null, DateOnly? Before = null)
{
    public bool IsValid => Page is >= 1 and <= 10000 && PageSize is >= 1 and <= 100
        && (State is null || Enum.IsDefined(State.Value)) && ExecutionId != Guid.Empty
        && (From is null || Before is null || From < Before);
}

internal sealed record WorkflowExecutionSummary(Guid Id, int FormVersionNumber, int WorkflowVersionNumber,
    WorkflowRunState State, int AttemptCount, DateTime CreatedUtc, DateTime UpdatedUtc, DateTime? CompletedUtc,
    WorkflowFailureCode? FailureCode);
internal sealed record WorkflowExecutionStep(int Number, string? ProviderAlias, WorkflowRunState State, int AttemptCount,
    DateTime UpdatedUtc, DateTime? CompletedUtc, WorkflowFailureCode? FailureCode);
internal sealed record WorkflowExecutionDetail(WorkflowExecutionSummary Execution, bool ConfigurationAvailable,
    IReadOnlyList<WorkflowExecutionStep> Steps);

internal interface IWorkflowDiagnosticsStore
{
    FormResult<FormPage<WorkflowExecutionSummary>> List(FormSiteAccess access, Guid formId, WorkflowExecutionQuery query);
    FormResult<WorkflowExecutionDetail> Detail(FormSiteAccess access, Guid formId, Guid executionId);
}

internal sealed class WorkflowDiagnostics(IWorkflowDiagnosticsAccessResolver resolver, IWorkflowDiagnosticsStore store)
{
    public Task<FormResult<FormPage<WorkflowExecutionSummary>>> ListAsync(Guid root, Guid formId, WorkflowExecutionQuery query, CancellationToken ct) =>
        Execute<FormPage<WorkflowExecutionSummary>>(root, access => formId == Guid.Empty || !query.IsValid
            ? new(FormOperationStatus.Invalid) : store.List(access, formId, query), ct);

    public Task<FormResult<WorkflowExecutionDetail>> DetailAsync(Guid root, Guid formId, Guid executionId, CancellationToken ct) =>
        Execute<WorkflowExecutionDetail>(root, access => formId == Guid.Empty || executionId == Guid.Empty
            ? new(FormOperationStatus.Invalid) : store.Detail(access, formId, executionId), ct);

    private async Task<FormResult<T>> Execute<T>(Guid root, Func<FormSiteAccess, FormResult<T>> operation, CancellationToken ct) where T : class
    {
        ct.ThrowIfCancellationRequested();
        FormSiteAccess? access = await resolver.ResolveAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (access is null || root == Guid.Empty || access.SiteRootKey != root || access.ActorKey == Guid.Empty)
            return new(FormOperationStatus.Forbidden);
        return operation(access);
    }
}
