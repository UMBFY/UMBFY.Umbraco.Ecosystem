using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class VerificationResponseModel
{
    public Guid Id { get; set; }
    public Guid DeploymentId { get; set; }
    public string DeploymentFingerprint { get; set; } = string.Empty;
    public Guid PlanId { get; set; }
    public string PlanFingerprint { get; set; } = string.Empty;
    public Guid TargetEnvironmentId { get; set; }
    public Guid? ObservedTargetSnapshotId { get; set; }
    public string? ObservedTargetSnapshotFingerprint { get; set; }
    public string? ExpectedStateDescriptor { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StartedBy { get; set; } = string.Empty;
    public DateTimeOffset StartedUtc { get; set; }
    public DateTimeOffset? SnapshotCapturedUtc { get; set; }
    public DateTimeOffset? CompletedUtc { get; set; }
    public string SchemaVersion { get; set; } = string.Empty;
    public string PolicyVersion { get; set; } = string.Empty;
    public string Fingerprint { get; set; } = string.Empty;
    public string? FailureCode { get; set; }
    public string? FailureMessage { get; set; }
    public VerificationSummaryResponseModel Summary { get; set; } = new();
    public IReadOnlyList<StepVerificationResponseModel> Steps { get; set; } = Array.Empty<StepVerificationResponseModel>();
    public IReadOnlyList<UnexpectedChangeResponseModel> UnexpectedChanges { get; set; } = Array.Empty<UnexpectedChangeResponseModel>();
    public IReadOnlyList<VerificationFindingResponseModel> Findings { get; set; } = Array.Empty<VerificationFindingResponseModel>();
}

public sealed class VerificationSummaryResponseModel
{
    public int TotalPlannedSteps { get; set; }
    public int Matched { get; set; }
    public int Mismatched { get; set; }
    public int NotExecuted { get; set; }
    public int Unverifiable { get; set; }
    public int UnexpectedAdded { get; set; }
    public int UnexpectedModified { get; set; }
    public int UnexpectedRemoved { get; set; }
    public int DependencyIssues { get; set; }
    public int DriftFindings { get; set; }
    public int Warnings { get; set; }
    public int Errors { get; set; }
}

public sealed class StepVerificationResponseModel
{
    public Guid DeploymentStepId { get; set; }
    public Guid PlanStepId { get; set; }
    public int Sequence { get; set; }
    public string Operation { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Identity { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? ExpectedState { get; set; }
    public string? ObservedState { get; set; }
    public string Status { get; set; } = string.Empty;
    public IReadOnlyList<string> Differences { get; set; } = Array.Empty<string>();
    public IReadOnlyList<string> Evidence { get; set; } = Array.Empty<string>();
}

public sealed class UnexpectedChangeResponseModel
{
    public string Kind { get; set; } = string.Empty;
    public string ItemKind { get; set; } = string.Empty;
    public string Identity { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? BaselineFingerprint { get; set; }
    public string? ObservedFingerprint { get; set; }
}

public sealed class VerificationFindingResponseModel
{
    public string Code { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public string? Kind { get; set; }
    public string? Identity { get; set; }
    public string? Expected { get; set; }
    public string? Observed { get; set; }
    public string? FieldPath { get; set; }
    public string Message { get; set; } = string.Empty;
}

public static class VerificationMapper
{
    public static VerificationResponseModel Map(DeploymentVerification v, bool includeDetails = true) =>
        new()
        {
            Id = v.Id,
            DeploymentId = v.DeploymentId,
            DeploymentFingerprint = v.DeploymentFingerprint,
            PlanId = v.PlanId,
            PlanFingerprint = v.PlanFingerprint,
            TargetEnvironmentId = v.TargetEnvironmentId,
            ObservedTargetSnapshotId = v.ObservedTargetSnapshotId,
            ObservedTargetSnapshotFingerprint = v.ObservedTargetSnapshotFingerprint,
            ExpectedStateDescriptor = v.ExpectedStateDescriptor,
            Status = v.Status.ToString(),
            StartedBy = v.StartedBy,
            StartedUtc = v.StartedUtc,
            SnapshotCapturedUtc = v.SnapshotCapturedUtc,
            CompletedUtc = v.CompletedUtc,
            SchemaVersion = v.SchemaVersion,
            PolicyVersion = v.PolicyVersion,
            Fingerprint = v.Fingerprint,
            FailureCode = v.FailureCode == VerificationFailureCode.None ? null : v.FailureCode.ToString(),
            FailureMessage = v.FailureMessage,
            Summary = new VerificationSummaryResponseModel
            {
                TotalPlannedSteps = v.Summary.TotalPlannedSteps,
                Matched = v.Summary.Matched,
                Mismatched = v.Summary.Mismatched,
                NotExecuted = v.Summary.NotExecuted,
                Unverifiable = v.Summary.Unverifiable,
                UnexpectedAdded = v.Summary.UnexpectedAdded,
                UnexpectedModified = v.Summary.UnexpectedModified,
                UnexpectedRemoved = v.Summary.UnexpectedRemoved,
                DependencyIssues = v.Summary.DependencyIssues,
                DriftFindings = v.Summary.DriftFindings,
                Warnings = v.Summary.Warnings,
                Errors = v.Summary.Errors,
            },
            Steps = includeDetails
                ? v.StepVerifications.Select(s => new StepVerificationResponseModel
                {
                    DeploymentStepId = s.DeploymentStepId,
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
                    Evidence = s.Evidence,
                }).ToArray()
                : Array.Empty<StepVerificationResponseModel>(),
            UnexpectedChanges = includeDetails
                ? v.UnexpectedChanges.Select(u => new UnexpectedChangeResponseModel
                {
                    Kind = u.Kind.ToString(),
                    ItemKind = u.ItemKind.ToString(),
                    Identity = u.Identity,
                    DisplayName = u.DisplayName,
                    BaselineFingerprint = u.BaselineFingerprint,
                    ObservedFingerprint = u.ObservedFingerprint,
                }).ToArray()
                : Array.Empty<UnexpectedChangeResponseModel>(),
            Findings = includeDetails
                ? v.Findings.Select(f => new VerificationFindingResponseModel
                {
                    Code = f.Code,
                    Severity = f.Severity.ToString(),
                    Kind = f.Kind?.ToString(),
                    Identity = f.Identity,
                    Expected = f.Expected,
                    Observed = f.Observed,
                    FieldPath = f.FieldPath,
                    Message = f.Message,
                }).ToArray()
                : Array.Empty<VerificationFindingResponseModel>(),
        };
}
