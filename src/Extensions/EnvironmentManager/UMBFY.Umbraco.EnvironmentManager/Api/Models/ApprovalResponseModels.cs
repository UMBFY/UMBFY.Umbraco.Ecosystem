using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class ApproveRequestModel
{
    public string? Comment { get; set; }

    public bool DestructiveAcknowledged { get; set; }

    public bool CriticalRiskAcknowledged { get; set; }
}

public sealed class RejectRequestModel
{
    public string? Reason { get; set; }
}

public sealed class CancelRequestModel
{
    public string? Reason { get; set; }
}

public sealed class ApprovalRequestResponseModel
{
    public required Guid Id { get; init; }
    public required Guid PlanId { get; init; }
    public required string PlanFingerprint { get; init; }
    public required string Status { get; init; }
    public required string RequestedBy { get; init; }
    public required DateTimeOffset RequestedUtc { get; init; }
    public required string PolicyVersion { get; init; }
    public required string SchemaVersion { get; init; }
    public required string RequestFingerprint { get; init; }
    public required int RequiredApprovals { get; init; }
    public required int ReceivedApprovals { get; init; }
    public required string OverallRisk { get; init; }
    public required int DestructiveSteps { get; init; }
    public required int CriticalSteps { get; init; }
    public required int HighSteps { get; init; }
    public required bool SelfApprovalAllowed { get; init; }
    public required bool DestructiveAcknowledgementRequired { get; init; }
    public required bool CriticalAcknowledgementRequired { get; init; }
    public required IReadOnlyList<string> RequirementReasons { get; init; }
    public string? InvalidationReason { get; init; }
    public DateTimeOffset? ExpiresUtc { get; init; }
    public required IReadOnlyList<ApprovalDecisionResponseModel> Decisions { get; init; }
    public required IReadOnlyList<ApprovalEventResponseModel> Events { get; init; }
}

public sealed class ApprovalDecisionResponseModel
{
    public required Guid Id { get; init; }
    public required string Decision { get; init; }
    public required string Actor { get; init; }
    public required DateTimeOffset DecidedUtc { get; init; }
    public required string PlanFingerprint { get; init; }
    public string? Comment { get; init; }
    public required bool DestructiveAcknowledged { get; init; }
    public required bool CriticalRiskAcknowledged { get; init; }
}

public sealed class ApprovalEventResponseModel
{
    public required Guid Id { get; init; }
    public required string Kind { get; init; }
    public required string Actor { get; init; }
    public required DateTimeOffset OccurredUtc { get; init; }
    public string? Reason { get; init; }
    public string? Metadata { get; init; }
}

public sealed class ExecutionEligibilityResponseModel
{
    public required Guid PlanId { get; init; }
    public required string PlanFingerprint { get; init; }
    public required string Status { get; init; }
    public Guid? ApprovalRequestId { get; init; }
    public required IReadOnlyList<string> Reasons { get; init; }
    public required DateTimeOffset EvaluatedUtc { get; init; }
    public required bool IsEligible { get; init; }
}

public static class ApprovalMapper
{
    public static ApprovalRequestResponseModel Map(ApprovalRequest request) =>
        new()
        {
            Id = request.Id,
            PlanId = request.PlanId,
            PlanFingerprint = request.PlanFingerprint,
            Status = request.Status.ToString(),
            RequestedBy = request.RequestedBy,
            RequestedUtc = request.RequestedUtc,
            PolicyVersion = request.PolicyVersion,
            SchemaVersion = request.SchemaVersion,
            RequestFingerprint = request.RequestFingerprint,
            RequiredApprovals = request.Requirement.MinimumApprovals,
            ReceivedApprovals = request.ReceivedApprovals,
            OverallRisk = request.OverallRisk.ToString(),
            DestructiveSteps = request.DestructiveSteps,
            CriticalSteps = request.CriticalSteps,
            HighSteps = request.HighSteps,
            SelfApprovalAllowed = request.Requirement.SelfApprovalAllowed,
            DestructiveAcknowledgementRequired = request.Requirement.DestructiveAcknowledgementRequired,
            CriticalAcknowledgementRequired = request.Requirement.CriticalAcknowledgementRequired,
            RequirementReasons = request.Requirement.Reasons,
            InvalidationReason = request.InvalidationReason,
            ExpiresUtc = request.ExpiresUtc,
            Decisions = request.Decisions.Select(d => new ApprovalDecisionResponseModel
            {
                Id = d.Id,
                Decision = d.Decision.ToString(),
                Actor = d.Actor,
                DecidedUtc = d.DecidedUtc,
                PlanFingerprint = d.PlanFingerprint,
                Comment = d.Comment,
                DestructiveAcknowledged = d.DestructiveAcknowledged,
                CriticalRiskAcknowledged = d.CriticalRiskAcknowledged,
            }).ToArray(),
            Events = request.Events
                .OrderBy(e => e.OccurredUtc)
                .Select(e => new ApprovalEventResponseModel
                {
                    Id = e.Id,
                    Kind = e.Kind.ToString(),
                    Actor = e.Actor,
                    OccurredUtc = e.OccurredUtc,
                    Reason = e.Reason,
                    Metadata = e.Metadata,
                }).ToArray(),
        };

    public static ExecutionEligibilityResponseModel Map(ExecutionEligibility eligibility) =>
        new()
        {
            PlanId = eligibility.PlanId,
            PlanFingerprint = eligibility.PlanFingerprint,
            Status = eligibility.Status.ToString(),
            ApprovalRequestId = eligibility.ApprovalRequestId,
            Reasons = eligibility.Reasons,
            EvaluatedUtc = eligibility.EvaluatedUtc,
            IsEligible = eligibility.IsEligible,
        };
}
