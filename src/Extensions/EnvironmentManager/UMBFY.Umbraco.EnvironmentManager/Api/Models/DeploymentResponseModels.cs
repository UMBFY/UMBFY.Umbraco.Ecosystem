using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

/// <summary>
/// A page of deployment history. Matches the Snapshots list envelope so the
/// backoffice can page the full history instead of showing a silent first page.
/// </summary>
public sealed class DeploymentListResponseModel
{
    public required IReadOnlyList<DeploymentResponseModel> Items { get; init; }

    /// <summary>Deployments matching the filters, ignoring paging.</summary>
    public required int Total { get; init; }

    public required int Skip { get; init; }

    public required int Take { get; init; }
}

public sealed class ExecutePlanRequestModel
{
    public bool ProductionConfirmed { get; set; }

    /// <summary>
    /// Forbidden. Clients must not submit mutation steps — any non-empty value is rejected.
    /// </summary>
    public IReadOnlyList<object>? Steps { get; set; }
}

public sealed class DeploymentResponseModel
{
    public Guid Id { get; set; }
    public Guid PlanId { get; set; }
    public string PlanFingerprint { get; set; } = string.Empty;
    public Guid? ApprovalRequestId { get; set; }
    public Guid SourceEnvironmentId { get; set; }
    public Guid TargetEnvironmentId { get; set; }
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// True while work may still be happening on the target. Decided server-side from
    /// <see cref="DeploymentStatusGroups"/> so the backoffice never keeps its own
    /// (previously wrong) list of status names.
    /// </summary>
    public bool IsActive { get; set; }

    public string StartedBy { get; set; } = string.Empty;
    public DateTimeOffset StartedUtc { get; set; }
    public DateTimeOffset? CompletedUtc { get; set; }
    public string SchemaVersion { get; set; } = string.Empty;
    public string PolicyVersion { get; set; } = string.Empty;
    public string DeploymentFingerprint { get; set; } = string.Empty;
    public string? FailureCode { get; set; }
    public string? FailureMessage { get; set; }
    public int SucceededSteps { get; set; }
    public int FailedSteps { get; set; }
    public int TotalSteps { get; set; }
    public bool CancellationRequested { get; set; }
    public IReadOnlyList<DeploymentStepResponseModel> Steps { get; set; } = Array.Empty<DeploymentStepResponseModel>();
}

public sealed class DeploymentStepResponseModel
{
    public Guid Id { get; set; }
    public int Sequence { get; set; }
    public string Operation { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Identity { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string PlanStepFingerprint { get; set; } = string.Empty;
    public string? FailureCode { get; set; }
    public string? FailureMessage { get; set; }
    public string? Message { get; set; }
}

public sealed class DeploymentEventResponseModel
{
    public Guid Id { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string Actor { get; set; } = string.Empty;
    public DateTimeOffset OccurredUtc { get; set; }
    public int? StepSequence { get; set; }
    public string? FailureCode { get; set; }
    public string? Reason { get; set; }
}

public static class DeploymentMapper
{
    public static DeploymentResponseModel Map(Deployment d, bool includeSteps = true) =>
        new()
        {
            Id = d.Id,
            PlanId = d.PlanId,
            PlanFingerprint = d.PlanFingerprint,
            ApprovalRequestId = d.ApprovalRequestId,
            SourceEnvironmentId = d.SourceEnvironmentId,
            TargetEnvironmentId = d.TargetEnvironmentId,
            Status = d.Status.ToString(),
            IsActive = DeploymentStatusGroups.IsActive(d.Status),
            StartedBy = d.StartedBy,
            StartedUtc = d.StartedUtc,
            CompletedUtc = d.CompletedUtc,
            SchemaVersion = d.SchemaVersion,
            PolicyVersion = d.PolicyVersion,
            DeploymentFingerprint = d.DeploymentFingerprint,
            FailureCode = d.FailureCode == DeploymentFailureCode.None ? null : d.FailureCode.ToString(),
            FailureMessage = d.FailureMessage,
            SucceededSteps = d.SucceededSteps,
            FailedSteps = d.FailedSteps,
            TotalSteps = d.Steps.Count,
            CancellationRequested = d.CancellationRequested,
            Steps = includeSteps
                ? d.Steps.Select(s => new DeploymentStepResponseModel
                {
                    Id = s.Id,
                    Sequence = s.Sequence,
                    Operation = s.Operation.ToString(),
                    Kind = s.Kind.ToString(),
                    Identity = s.Identity,
                    DisplayName = s.DisplayName,
                    Status = s.Status.ToString(),
                    PlanStepFingerprint = s.PlanStepFingerprint,
                    FailureCode = s.FailureCode == DeploymentFailureCode.None ? null : s.FailureCode.ToString(),
                    FailureMessage = s.FailureMessage,
                    Message = s.Result?.Message,
                }).ToArray()
                : Array.Empty<DeploymentStepResponseModel>(),
        };

    public static DeploymentEventResponseModel Map(DeploymentEvent e) =>
        new()
        {
            Id = e.Id,
            Kind = e.Kind.ToString(),
            Actor = e.Actor,
            OccurredUtc = e.OccurredUtc,
            StepSequence = e.StepSequence,
            FailureCode = e.FailureCode == DeploymentFailureCode.None ? null : e.FailureCode.ToString(),
            Reason = e.Reason,
        };
}
