using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.Inqivo.Persistence.Workflows;

internal sealed record WorkflowEnqueue(Guid WorkflowVersionId, WorkflowDefinition Definition)
{
    /// <summary>A new publication requires an explicitly published workflow; never inherit or fall back.</summary>
    public static bool TrySelect(IScope scope, Guid siteRootKey, InqivoFormVersionDto publication,
        FormDefinition form, WorkflowActionCatalog catalog, out WorkflowEnqueue? selected)
    {
        selected = null;
        if (!NPocoWorkflowConfigurationStore.TryReadLatest(scope, siteRootKey, publication, out InqivoWorkflowVersionDto? latest))
            return false;
        if (latest is null || latest.FormVersionId != publication.Id)
            return true;
        if (!WorkflowDefinitionCodec.TryRead(latest.SchemaVersion, latest.DefinitionJson, form, catalog, out WorkflowDefinition? definition))
            return false;
        if (definition!.Actions.Count > 0)
            selected = new(latest.Id, definition);
        return true;
    }

    /// <summary>Only called inside the existing acceptance transaction; no provider invocation or I/O.</summary>
    public void Insert(IScope scope, InqivoSubmissionDto submission)
    {
        var execution = new InqivoWorkflowExecutionDto
        {
            Id = Guid.NewGuid(), SubmissionId = submission.Id, WorkflowVersionId = WorkflowVersionId,
            Status = (int)WorkflowPendingState.Pending, AttemptCount = 0,
            CreatedUtc = submission.AcceptedUtc, UpdatedUtc = submission.AcceptedUtc,
        };
        scope.Database.Insert(execution);
        scope.Database.Insert(new InqivoWorkflowOutboxDto
        {
            Id = Guid.NewGuid(), ExecutionId = execution.Id, AvailableUtc = submission.AcceptedUtc,
        });
        for (int i = 0; i < Definition.Actions.Count; i++)
        {
            scope.Database.Insert(new InqivoWorkflowStepDto
            {
                Id = Guid.NewGuid(), ExecutionId = execution.Id, ActionId = Definition.Actions[i].Id,
                StepNumber = i + 1, Status = (int)WorkflowPendingState.Pending, AttemptCount = 0,
                UpdatedUtc = submission.AcceptedUtc,
            });
        }
    }
}
