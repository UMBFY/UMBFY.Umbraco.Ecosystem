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
    public const string ContactTableName = "umbfyInqivoContact";
    public const string LeadTableName = "umbfyInqivoLead";
    public const string LeadSubmissionTableName = "umbfyInqivoLeadSubmission";
    public const string LeadActivityTableName = "umbfyInqivoLeadActivity";
    public const string LeadWorkTableName = "umbfyInqivoLeadWork";
    public const string LeadNoteTableName = "umbfyInqivoLeadNote";
    public const string LeadErasureTableName = "umbfyInqivoLeadErasure";
    public const string WorkflowLeadOriginTableName = "umbfyInqivoWorkflowLeadOrigin";
    public const string WorkflowLeadOriginState = "inqivo-workflow-lead-origin-v1";
    public const string LeadFollowUpState = "inqivo-lead-follow-up-v1";
    public const string LeadPersistenceState = "inqivo-lead-persistence-v1";
    public const string WorkflowPersistenceState = "inqivo-workflow-persistence-v1";
    public const string ErasureState = "inqivo-submission-erasure-v1";
    public const string SubmissionsState = "inqivo-submissions-v1";
    public const string InitialFormsState = "inqivo-forms-v1";
}
