namespace UMBFY.Umbraco.Inqivo.Persistence;

/// <summary>Package-owned database identifiers; not a public form API.</summary>
internal static class InqivoPersistenceConstants
{
    public const string FormTableName = "umbfyInqivoForm";
    public const string FormVersionTableName = "umbfyInqivoFormVersion";
    public const string SubmissionTableName = "umbfyInqivoSubmission";
    public const string ConsentTableName = "umbfyInqivoConsent";
    public const string ErasureTableName = "umbfyInqivoSubmissionErasure";
    public const string WorkflowVersionTableName = "umbfyInqivoWorkflowVersion";
    public const string WorkflowExecutionTableName = "umbfyInqivoWorkflowExecution";
    public const string WorkflowOutboxTableName = "umbfyInqivoWorkflowOutbox";
    public const string WorkflowStepTableName = "umbfyInqivoWorkflowStep";
    public const string WorkflowPersistenceState = "inqivo-workflow-persistence-v1";
    public const string ErasureState = "inqivo-submission-erasure-v1";
    public const string SubmissionsState = "inqivo-submissions-v1";
    public const string InitialFormsState = "inqivo-forms-v1";
}
