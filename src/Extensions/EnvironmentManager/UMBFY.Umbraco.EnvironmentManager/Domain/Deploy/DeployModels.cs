using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Deploy;

/// <summary>Who is deploying, as the server knows them.</summary>
/// <param name="Name">Recorded on the approval and the deployment.</param>
/// <param name="CanApprove">Whether they hold the approve permission.</param>
public sealed record DeployActor(string Name, bool CanApprove);

/// <summary>What is different right now, and what deploying it would take.</summary>
/// <param name="Comparison">Null when the two sites could not be compared.</param>
/// <param name="Differences">Everything that is not the same on both sides.</param>
/// <param name="Rule">Rule for the target.</param>
/// <param name="RefusalReason">Why these differences cannot be deployed at the moment; null when they can.</param>
public sealed record DeployPreview(
    EnvironmentComparison? Comparison,
    IReadOnlyList<EnvironmentDifference> Differences,
    DeploymentRule Rule,
    string? RefusalReason)
{
    /// <summary>What to know before overwriting an item, by the stable key of its difference.</summary>
    public IReadOnlyDictionary<string, string> Warnings { get; init; } = new Dictionary<string, string>();
}

/// <param name="ComparisonId">The preview the person looked at.</param>
/// <param name="DifferenceKeys">What they ticked.</param>
/// <param name="Confirmed">They have seen and accepted everything a previous answer asked them to confirm.</param>
public sealed record DeployRequest(Guid ComparisonId, IReadOnlyList<string> DifferenceKeys, bool Confirmed);

public enum DeployStatus
{
    /// <summary>Cannot be deployed; nothing was applied.</summary>
    Refused = 0,

    /// <summary>One of the sites changed since the preview; nothing was applied.</summary>
    ReviewAgain = 1,

    /// <summary>Send the same request again with <see cref="DeployRequest.Confirmed"/>; nothing was applied.</summary>
    ConfirmationRequired = 2,

    /// <summary>Someone with the approve permission has to say yes; nothing was applied.</summary>
    WaitingForApproval = 3,

    /// <summary>Everything was applied. <see cref="DeployOutcome.Verification"/> says whether it was found on the target.</summary>
    Deployed = 4,

    /// <summary>It ran but did not finish. The deployment says how far it got.</summary>
    Failed = 5,
}

/// <param name="Status">How far it got.</param>
/// <param name="Message">One sentence for the person deploying.</param>
/// <param name="Reasons">What has to be confirmed, or what stands in the way.</param>
/// <param name="Plan">Null when it was refused before there was a plan.</param>
/// <param name="Approval">The approval on record for the plan.</param>
/// <param name="Deployment">Null when nothing was started.</param>
/// <param name="Verification">Null when nothing was deployed, or it could not be checked.</param>
public sealed record DeployOutcome(
    DeployStatus Status,
    string Message,
    IReadOnlyList<string> Reasons,
    PromotionPlan? Plan = null,
    ApprovalRequest? Approval = null,
    Deployment? Deployment = null,
    DeploymentVerification? Verification = null)
{
    public static DeployOutcome Refuse(string message, IReadOnlyList<string>? reasons = null, PromotionPlan? plan = null) =>
        new(DeployStatus.Refused, message, reasons ?? [], plan);
}

/// <summary>A deployment that waits for approval, or is approved and not deployed yet.</summary>
public sealed record PendingDeployment(ApprovalRequest Approval, PromotionPlan Plan);
