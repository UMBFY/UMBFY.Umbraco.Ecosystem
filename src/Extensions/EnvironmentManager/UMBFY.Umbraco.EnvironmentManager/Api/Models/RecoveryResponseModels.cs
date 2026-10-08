using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class AssessRecoveryRequestModel
{
    public string? Mode { get; set; }

    public IReadOnlyList<string>? SelectedKeys { get; set; }
}

public sealed class CreateRecoveryPlanRequestModel
{
    public string? Mode { get; set; }

    public IReadOnlyList<string>? SelectedKeys { get; set; }
}

public sealed class ExecuteRecoveryRequestModel
{
    public bool ProductionConfirmed { get; set; }

    /// <summary>Rejected when present — clients must never supply recovery steps.</summary>
    public IReadOnlyList<object>? Steps { get; set; }
}

public sealed class ApproveRecoveryRequestModel
{
    public string? Comment { get; set; }

    public bool DestructiveAcknowledged { get; set; }

    public bool CriticalAcknowledged { get; set; }
}

public sealed class RejectRecoveryRequestModel
{
    public string? Comment { get; set; }
}

public sealed class RecoveryAssessmentResponseModel
{
    public required Guid Id { get; init; }
    public required Guid DeploymentId { get; init; }
    public required string DeploymentFingerprint { get; init; }
    public required Guid PlanId { get; init; }
    public required string PlanFingerprint { get; init; }
    public required string Status { get; init; }
    public required string Mode { get; init; }
    public required string Actor { get; init; }
    public required DateTimeOffset StartedUtc { get; init; }
    public required DateTimeOffset CompletedUtc { get; init; }
    public required string Fingerprint { get; init; }
    public string? FailureMessage { get; init; }
    public required RecoveryAssessmentSummaryResponseModel Summary { get; init; }
    public IReadOnlyList<RecoveryFindingResponseModel>? Findings { get; init; }
    public IReadOnlyList<RecoveryRecommendedOperationResponseModel>? RecommendedOperations { get; init; }
}

public sealed class RecoveryAssessmentSummaryResponseModel
{
    public required int AppliedCount { get; init; }
    public required int UnappliedCount { get; init; }
    public required int SubsequentCount { get; init; }
    public required int ConflictCount { get; init; }
    public required int BlockingCount { get; init; }
    public required int WarningCount { get; init; }
    public required int RecommendedStepCount { get; init; }
}

public sealed class RecoveryFindingResponseModel
{
    public required string Code { get; init; }
    public required string Severity { get; init; }
    public string? Kind { get; init; }
    public string? Identity { get; init; }
    public string? Expected { get; init; }
    public string? Observed { get; init; }
    public string? FieldPath { get; init; }
    public required string Message { get; init; }
}

public sealed class RecoveryRecommendedOperationResponseModel
{
    public required string Operation { get; init; }
    public required string Kind { get; init; }
    public required string Identity { get; init; }
    public required string DisplayName { get; init; }
    public required string StableKey { get; init; }
    public string? BlockedReason { get; init; }
}

public sealed class RecoveryPlanResponseModel
{
    public required Guid Id { get; init; }
    public required Guid AssessmentId { get; init; }
    public required Guid DeploymentId { get; init; }
    public required Guid TargetEnvironmentId { get; init; }
    public required string Status { get; init; }
    public required string Mode { get; init; }
    public required string CreatedBy { get; init; }
    public required DateTimeOffset CreatedUtc { get; init; }
    public required string Fingerprint { get; init; }
    public required bool Destructive { get; init; }
    public required string RiskLevel { get; init; }
    public required int StepCount { get; init; }
    public IReadOnlyList<RecoveryPlanStepResponseModel>? Steps { get; init; }
    public IReadOnlyList<RecoveryFindingResponseModel>? Findings { get; init; }
}

public sealed class RecoveryPlanStepResponseModel
{
    public required Guid Id { get; init; }
    public required int Sequence { get; init; }
    public required string Operation { get; init; }
    public required string Kind { get; init; }
    public required string Identity { get; init; }
    public required string DisplayName { get; init; }
    public required string StableKey { get; init; }
    public required string Fingerprint { get; init; }
    public string? BlockedReason { get; init; }
}

public sealed class RecoveryApprovalResponseModel
{
    public required Guid Id { get; init; }
    public required Guid RecoveryPlanId { get; init; }
    public required string RecoveryPlanFingerprint { get; init; }
    public required string Status { get; init; }
    public required string RequestedBy { get; init; }
    public required DateTimeOffset RequestedUtc { get; init; }
    public string? DecidedBy { get; init; }
    public DateTimeOffset? DecidedUtc { get; init; }
    public string? Comment { get; init; }
    public required bool DestructiveAcknowledged { get; init; }
    public required bool CriticalAcknowledged { get; init; }
    public required string Fingerprint { get; init; }
}

public sealed class RecoveryExecutionResponseModel
{
    public required Guid Id { get; init; }
    public required Guid RecoveryPlanId { get; init; }
    public required string RecoveryPlanFingerprint { get; init; }
    public required Guid DeploymentId { get; init; }
    public required Guid AssessmentId { get; init; }
    public required Guid TargetEnvironmentId { get; init; }
    public required string Status { get; init; }
    public required string StartedBy { get; init; }
    public required DateTimeOffset StartedUtc { get; init; }
    public DateTimeOffset? CompletedUtc { get; init; }
    public required string ExecutionFingerprint { get; init; }
    public string? FailureCode { get; init; }
    public string? FailureMessage { get; init; }
    public required int SucceededSteps { get; init; }
    public required int FailedSteps { get; init; }
    public Guid? ObservedPostSnapshotId { get; init; }
    public Guid? VerificationId { get; init; }
    public IReadOnlyList<RecoveryExecutionStepResponseModel>? Steps { get; init; }
}

public sealed class RecoveryExecutionStepResponseModel
{
    public required Guid Id { get; init; }
    public required int Sequence { get; init; }
    public required string Operation { get; init; }
    public required string Kind { get; init; }
    public required string Identity { get; init; }
    public required string DisplayName { get; init; }
    public required string Status { get; init; }
    public required string PlanStepFingerprint { get; init; }
    public string? FailureMessage { get; init; }
    public string? Message { get; init; }
}

public sealed class RecoveryVerificationResponseModel
{
    public required Guid Id { get; init; }
    public required Guid ExecutionId { get; init; }
    public required string Status { get; init; }
    public required Guid ObservedSnapshotId { get; init; }
    public required string Fingerprint { get; init; }
    public required string Summary { get; init; }
    public required DateTimeOffset StartedUtc { get; init; }
    public required DateTimeOffset CompletedUtc { get; init; }
    public required IReadOnlyList<RecoveryStepVerificationResponseModel> StepResults { get; init; }
    public required IReadOnlyList<RecoveryFindingResponseModel> Findings { get; init; }
}

public sealed class RecoveryStepVerificationResponseModel
{
    public required Guid PlanStepId { get; init; }
    public required int Sequence { get; init; }
    public required string Operation { get; init; }
    public required string Kind { get; init; }
    public required string Identity { get; init; }
    public required string DisplayName { get; init; }
    public string? ExpectedState { get; init; }
    public string? ObservedState { get; init; }
    public required string Status { get; init; }
    public required IReadOnlyList<string> Differences { get; init; }
}

public static class RecoveryMapper
{
    public static RecoveryAssessmentResponseModel Map(RecoveryAssessment a, bool includeDetails = true) =>
        new()
        {
            Id = a.Id,
            DeploymentId = a.DeploymentId,
            DeploymentFingerprint = a.DeploymentFingerprint,
            PlanId = a.PlanId,
            PlanFingerprint = a.PlanFingerprint,
            Status = a.Status.ToString(),
            Mode = a.Mode.ToString(),
            Actor = a.Actor,
            StartedUtc = a.StartedUtc,
            CompletedUtc = a.CompletedUtc,
            Fingerprint = a.Fingerprint,
            FailureMessage = a.FailureMessage,
            Summary = new RecoveryAssessmentSummaryResponseModel
            {
                AppliedCount = a.Summary.AppliedCount,
                UnappliedCount = a.Summary.UnappliedCount,
                SubsequentCount = a.Summary.SubsequentCount,
                ConflictCount = a.Summary.ConflictCount,
                BlockingCount = a.Summary.BlockingCount,
                WarningCount = a.Summary.WarningCount,
                RecommendedStepCount = a.Summary.RecommendedStepCount,
            },
            Findings = includeDetails
                ? a.Findings.Select(MapFinding).ToArray()
                : null,
            RecommendedOperations = includeDetails
                ? a.RecommendedOperations.Select(o => new RecoveryRecommendedOperationResponseModel
                {
                    Operation = o.Operation.ToString(),
                    Kind = o.Kind.ToString(),
                    Identity = o.Identity,
                    DisplayName = o.DisplayName,
                    StableKey = o.StableKey,
                    BlockedReason = o.BlockedReason,
                }).ToArray()
                : null,
        };

    public static RecoveryPlanResponseModel Map(RecoveryPlan plan, bool includeSteps = true) =>
        new()
        {
            Id = plan.Id,
            AssessmentId = plan.AssessmentId,
            DeploymentId = plan.DeploymentId,
            TargetEnvironmentId = plan.TargetEnvironmentId,
            Status = plan.Status.ToString(),
            Mode = plan.Mode.ToString(),
            CreatedBy = plan.CreatedBy,
            CreatedUtc = plan.CreatedUtc,
            Fingerprint = plan.Fingerprint,
            Destructive = plan.Destructive,
            RiskLevel = plan.RiskLevel.ToString(),
            StepCount = plan.Steps.Count,
            Steps = includeSteps
                ? plan.Steps.Select(s => new RecoveryPlanStepResponseModel
                {
                    Id = s.Id,
                    Sequence = s.Sequence,
                    Operation = s.Operation.ToString(),
                    Kind = s.Kind.ToString(),
                    Identity = s.Identity,
                    DisplayName = s.DisplayName,
                    StableKey = s.StableKey,
                    Fingerprint = s.Fingerprint,
                    BlockedReason = s.BlockedReason,
                }).ToArray()
                : null,
            Findings = includeSteps ? plan.Findings.Select(MapFinding).ToArray() : null,
        };

    public static RecoveryApprovalResponseModel Map(RecoveryApproval a) =>
        new()
        {
            Id = a.Id,
            RecoveryPlanId = a.RecoveryPlanId,
            RecoveryPlanFingerprint = a.RecoveryPlanFingerprint,
            Status = a.Status.ToString(),
            RequestedBy = a.RequestedBy,
            RequestedUtc = a.RequestedUtc,
            DecidedBy = a.DecidedBy,
            DecidedUtc = a.DecidedUtc,
            Comment = a.Comment,
            DestructiveAcknowledged = a.DestructiveAcknowledged,
            CriticalAcknowledged = a.CriticalAcknowledged,
            Fingerprint = a.Fingerprint,
        };

    public static RecoveryExecutionResponseModel Map(RecoveryExecution e, bool includeSteps = true) =>
        new()
        {
            Id = e.Id,
            RecoveryPlanId = e.RecoveryPlanId,
            RecoveryPlanFingerprint = e.RecoveryPlanFingerprint,
            DeploymentId = e.DeploymentId,
            AssessmentId = e.AssessmentId,
            TargetEnvironmentId = e.TargetEnvironmentId,
            Status = e.Status.ToString(),
            StartedBy = e.StartedBy,
            StartedUtc = e.StartedUtc,
            CompletedUtc = e.CompletedUtc,
            ExecutionFingerprint = e.ExecutionFingerprint,
            FailureCode = e.FailureCode == RecoveryFailureCode.None ? null : e.FailureCode.ToString(),
            FailureMessage = e.FailureMessage,
            SucceededSteps = e.SucceededSteps,
            FailedSteps = e.FailedSteps,
            ObservedPostSnapshotId = e.ObservedPostSnapshotId,
            VerificationId = e.VerificationId,
            Steps = includeSteps
                ? e.Steps.Select(s => new RecoveryExecutionStepResponseModel
                {
                    Id = s.Id,
                    Sequence = s.Sequence,
                    Operation = s.Operation.ToString(),
                    Kind = s.Kind.ToString(),
                    Identity = s.Identity,
                    DisplayName = s.DisplayName,
                    Status = s.Status.ToString(),
                    PlanStepFingerprint = s.PlanStepFingerprint,
                    FailureMessage = s.FailureMessage,
                    Message = s.Result?.Message,
                }).ToArray()
                : null,
        };

    public static RecoveryVerificationResponseModel Map(RecoveryVerification v) =>
        new()
        {
            Id = v.Id,
            ExecutionId = v.ExecutionId,
            Status = v.Status.ToString(),
            ObservedSnapshotId = v.ObservedSnapshotId,
            Fingerprint = v.Fingerprint,
            Summary = v.Summary,
            StartedUtc = v.StartedUtc,
            CompletedUtc = v.CompletedUtc,
            StepResults = v.StepResults.Select(s => new RecoveryStepVerificationResponseModel
            {
                PlanStepId = s.PlanStepId,
                Sequence = s.Sequence,
                Operation = s.Operation.ToString(),
                Kind = s.Kind.ToString(),
                Identity = s.Identity,
                DisplayName = s.DisplayName,
                ExpectedState = s.ExpectedState,
                ObservedState = s.ObservedState,
                Status = s.Status.ToString(),
                Differences = s.Differences,
            }).ToArray(),
            Findings = v.Findings.Select(MapFinding).ToArray(),
        };

    private static RecoveryFindingResponseModel MapFinding(RecoveryFinding f) =>
        new()
        {
            Code = f.Code,
            Severity = f.Severity.ToString(),
            Kind = f.Kind?.ToString(),
            Identity = f.Identity,
            Expected = f.Expected,
            Observed = f.Observed,
            FieldPath = f.FieldPath,
            Message = f.Message,
        };
}
