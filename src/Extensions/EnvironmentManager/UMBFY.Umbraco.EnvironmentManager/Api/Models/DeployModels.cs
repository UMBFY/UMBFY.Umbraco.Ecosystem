using UMBFY.Umbraco.EnvironmentManager.Domain.Deploy;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class DeployPreviewRequestModel
{
    public Guid SourceEnvironmentId { get; set; }

    public Guid TargetEnvironmentId { get; set; }
}

public sealed class DeployRequestModel
{
    /// <summary>From the preview.</summary>
    public Guid ComparisonId { get; set; }

    /// <summary>Stable keys of the differences to deploy.</summary>
    public IReadOnlyList<string> DifferenceKeys { get; set; } = [];

    /// <summary>True when the person accepted what a previous answer asked them to confirm.</summary>
    public bool Confirmed { get; set; }
}

public sealed class DeployPreviewResponseModel
{
    public Guid? ComparisonId { get; set; }

    /// <summary>Direct, Confirm or Approval.</summary>
    public string Rule { get; set; } = string.Empty;

    /// <summary>Why nothing can be deployed at the moment; null when it can.</summary>
    public string? RefusalReason { get; set; }

    /// <summary>Items that are the same on both sites.</summary>
    public int UnchangedCount { get; set; }

    public IReadOnlyList<ComparisonDifferenceResponseModel> Differences { get; set; } = [];
}

public sealed class DeployOutcomeResponseModel
{
    /// <summary>Refused, ReviewAgain, ConfirmationRequired, WaitingForApproval, Deployed or Failed.</summary>
    public string Status { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public IReadOnlyList<string> Reasons { get; set; } = [];

    public Guid? PlanId { get; set; }

    public Guid? ApprovalRequestId { get; set; }

    public DeploymentResponseModel? Deployment { get; set; }

    public VerificationResponseModel? Verification { get; set; }
}

public sealed class PendingDeploymentResponseModel
{
    public Guid ApprovalRequestId { get; set; }

    /// <summary>Pending or Approved.</summary>
    public string Status { get; set; } = string.Empty;

    public Guid SourceEnvironmentId { get; set; }

    public Guid TargetEnvironmentId { get; set; }

    public string RequestedBy { get; set; } = string.Empty;

    public DateTimeOffset RequestedUtc { get; set; }

    public int MinimumApprovals { get; set; }

    public int ReceivedApprovals { get; set; }

    public bool DestructiveAcknowledgementRequired { get; set; }

    public bool CriticalAcknowledgementRequired { get; set; }

    /// <summary>What would change, as "Create Article page".</summary>
    public IReadOnlyList<string> Changes { get; set; } = [];
}

public static class DeployMapper
{
    public static DeployPreviewResponseModel Map(DeployPreview preview) => new()
    {
        ComparisonId = preview.Comparison?.Id,
        Rule = preview.Rule.ToString(),
        RefusalReason = preview.RefusalReason,
        UnchangedCount = (preview.Comparison?.Differences.Count ?? 0) - preview.Differences.Count,
        Differences = preview.Differences.Select(ComparisonMapper.MapDifference).ToArray(),
    };

    public static DeployOutcomeResponseModel Map(DeployOutcome outcome) => new()
    {
        Status = outcome.Status.ToString(),
        Message = outcome.Message,
        Reasons = outcome.Reasons,
        PlanId = outcome.Plan?.Id,
        ApprovalRequestId = outcome.Approval?.Id,
        Deployment = outcome.Deployment is null ? null : DeploymentMapper.Map(outcome.Deployment),
        Verification = outcome.Verification is null ? null : VerificationMapper.Map(outcome.Verification),
    };

    public static PendingDeploymentResponseModel Map(PendingDeployment pending) => new()
    {
        ApprovalRequestId = pending.Approval.Id,
        Status = pending.Approval.Status.ToString(),
        SourceEnvironmentId = pending.Plan.SourceEnvironmentId,
        TargetEnvironmentId = pending.Plan.TargetEnvironmentId,
        RequestedBy = pending.Approval.RequestedBy,
        RequestedUtc = pending.Approval.RequestedUtc,
        MinimumApprovals = pending.Approval.Requirement.MinimumApprovals,
        ReceivedApprovals = pending.Approval.ReceivedApprovals,
        DestructiveAcknowledgementRequired = pending.Approval.Requirement.DestructiveAcknowledgementRequired,
        CriticalAcknowledgementRequired = pending.Approval.Requirement.CriticalAcknowledgementRequired,
        Changes = pending.Plan.Steps
            .Where(s => s.Operation != Domain.Planning.PlanOperation.NoOp)
            .Select(s => $"{s.Operation} {s.DisplayName}")
            .ToArray(),
    };
}
