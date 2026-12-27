using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Deploy;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class DeployPreviewRequestModel
{
    public Guid SourceEnvironmentId { get; set; }

    public Guid TargetEnvironmentId { get; set; }

    /// <summary>The content and media to deploy. Without it the schema of the two sites is compared.</summary>
    public DeployContentRequestModel? Content { get; set; }
}

public sealed class DeployContentRequestModel
{
    /// <summary>Keys of documents. The empty key is the root of the tree.</summary>
    public IReadOnlyList<Guid> Documents { get; set; } = [];

    /// <summary>Keys of media. The empty key is the root of the tree.</summary>
    public IReadOnlyList<Guid> Media { get; set; } = [];

    /// <summary>Everything below them as well.</summary>
    public bool Descendants { get; set; }

    /// <summary>The media the documents use as well.</summary>
    public bool LinkedMedia { get; set; }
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

    /// <summary>What to know before overwriting an item, by the stable key of its difference.</summary>
    public IReadOnlyDictionary<string, string> Warnings { get; set; } = new Dictionary<string, string>();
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
    /// <summary>Null when nothing was picked.</summary>
    public static ContentScope? Map(DeployContentRequestModel? content) =>
        content is null || (content.Documents.Count == 0 && content.Media.Count == 0)
            ? null
            : new ContentScope
            {
                Documents = content.Documents,
                Media = content.Media,
                Descendants = content.Descendants,
                LinkedMedia = content.LinkedMedia,
            };

    public static DeployPreviewResponseModel Map(DeployPreview preview) => new()
    {
        ComparisonId = preview.Comparison?.Id,
        Rule = preview.Rule.ToString(),
        RefusalReason = preview.RefusalReason,
        UnchangedCount = preview.Comparison?.Differences.Count(d => d.State == DifferenceState.Unchanged) ?? 0,
        Warnings = preview.Warnings,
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
