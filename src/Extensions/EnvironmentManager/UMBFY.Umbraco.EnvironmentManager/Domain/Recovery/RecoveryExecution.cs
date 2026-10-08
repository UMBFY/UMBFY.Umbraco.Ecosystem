using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>
/// Recovery execution bound to an approved recovery plan.
/// Clients cannot supply steps — only RecoveryPlanId is accepted.
/// </summary>
public sealed class RecoveryExecution
{
    public RecoveryExecution(
        Guid id,
        Guid recoveryPlanId,
        string recoveryPlanFingerprint,
        Guid deploymentId,
        Guid assessmentId,
        Guid targetEnvironmentId,
        string? targetRemoteIdentity,
        RecoveryExecutionStatus status,
        string startedBy,
        DateTimeOffset startedUtc,
        DateTimeOffset? completedUtc,
        string schemaVersion,
        string policyVersion,
        string executionFingerprint,
        IReadOnlyList<RecoveryExecutionStep> steps,
        IReadOnlyList<RecoveryAuditEvent> events,
        RecoveryFailureCode failureCode = RecoveryFailureCode.None,
        string? failureMessage = null,
        int succeededSteps = 0,
        int failedSteps = 0,
        Guid? observedPostSnapshotId = null,
        Guid? verificationId = null,
        RecoveryVerification? verification = null,
        int concurrencyToken = 0)
    {
        Id = id;
        RecoveryPlanId = recoveryPlanId;
        RecoveryPlanFingerprint = Ensure.NotEmpty(recoveryPlanFingerprint, nameof(recoveryPlanFingerprint));
        DeploymentId = deploymentId;
        AssessmentId = assessmentId;
        TargetEnvironmentId = targetEnvironmentId;
        TargetRemoteIdentity = string.IsNullOrWhiteSpace(targetRemoteIdentity) ? null : targetRemoteIdentity.Trim();
        Status = status;
        StartedBy = Ensure.NotEmpty(startedBy, nameof(startedBy)).Trim();
        StartedUtc = startedUtc;
        CompletedUtc = completedUtc;
        SchemaVersion = Ensure.NotEmpty(schemaVersion, nameof(schemaVersion));
        PolicyVersion = Ensure.NotEmpty(policyVersion, nameof(policyVersion));
        ExecutionFingerprint = Ensure.NotEmpty(executionFingerprint, nameof(executionFingerprint));
        Steps = (steps ?? Array.Empty<RecoveryExecutionStep>()).OrderBy(s => s.Sequence).ToArray();
        Events = (events ?? Array.Empty<RecoveryAuditEvent>())
            .OrderBy(e => e.OccurredUtc)
            .ThenBy(e => e.Id)
            .ToArray();
        FailureCode = failureCode;
        FailureMessage = string.IsNullOrWhiteSpace(failureMessage) ? null : failureMessage.Trim();
        SucceededSteps = succeededSteps >= 0 ? succeededSteps : Steps.Count(s => s.Status == RecoveryStepStatus.Succeeded);
        FailedSteps = failedSteps >= 0 ? failedSteps : Steps.Count(s => s.Status == RecoveryStepStatus.Failed);
        ObservedPostSnapshotId = observedPostSnapshotId;
        VerificationId = verificationId;
        Verification = verification;
        ConcurrencyToken = concurrencyToken;
    }

    public Guid Id { get; }
    public Guid RecoveryPlanId { get; }
    public string RecoveryPlanFingerprint { get; }
    public Guid DeploymentId { get; }
    public Guid AssessmentId { get; }
    public Guid TargetEnvironmentId { get; }
    public string? TargetRemoteIdentity { get; }
    public RecoveryExecutionStatus Status { get; }
    public string StartedBy { get; }
    public DateTimeOffset StartedUtc { get; }
    public DateTimeOffset? CompletedUtc { get; }
    public string SchemaVersion { get; }
    public string PolicyVersion { get; }
    public string ExecutionFingerprint { get; }
    public IReadOnlyList<RecoveryExecutionStep> Steps { get; }
    public IReadOnlyList<RecoveryAuditEvent> Events { get; }
    public RecoveryFailureCode FailureCode { get; }
    public string? FailureMessage { get; }
    public int SucceededSteps { get; }
    public int FailedSteps { get; }
    public Guid? ObservedPostSnapshotId { get; }
    public Guid? VerificationId { get; }
    public RecoveryVerification? Verification { get; }
    public int ConcurrencyToken { get; }

    public bool IsTerminal => Status is RecoveryExecutionStatus.Restored
        or RecoveryExecutionStatus.PartiallyRestored
        or RecoveryExecutionStatus.Failed
        or RecoveryExecutionStatus.Cancelled
        or RecoveryExecutionStatus.RecoveryRequired;

    public RecoveryExecution With(
        RecoveryExecutionStatus? status = null,
        DateTimeOffset? completedUtc = null,
        IReadOnlyList<RecoveryExecutionStep>? steps = null,
        IReadOnlyList<RecoveryAuditEvent>? events = null,
        RecoveryFailureCode? failureCode = null,
        string? failureMessage = null,
        int? succeededSteps = null,
        int? failedSteps = null,
        Guid? observedPostSnapshotId = null,
        Guid? verificationId = null,
        RecoveryVerification? verification = null,
        int? concurrencyToken = null)
    {
        IReadOnlyList<RecoveryExecutionStep> nextSteps = steps ?? Steps;
        return new RecoveryExecution(
            Id,
            RecoveryPlanId,
            RecoveryPlanFingerprint,
            DeploymentId,
            AssessmentId,
            TargetEnvironmentId,
            TargetRemoteIdentity,
            status ?? Status,
            StartedBy,
            StartedUtc,
            completedUtc ?? CompletedUtc,
            SchemaVersion,
            PolicyVersion,
            ExecutionFingerprint,
            nextSteps,
            events ?? Events,
            failureCode ?? FailureCode,
            failureMessage ?? FailureMessage,
            succeededSteps ?? nextSteps.Count(s => s.Status == RecoveryStepStatus.Succeeded),
            failedSteps ?? nextSteps.Count(s => s.Status == RecoveryStepStatus.Failed),
            observedPostSnapshotId ?? ObservedPostSnapshotId,
            verificationId ?? VerificationId,
            verification ?? Verification,
            concurrencyToken ?? ConcurrencyToken);
    }
}
