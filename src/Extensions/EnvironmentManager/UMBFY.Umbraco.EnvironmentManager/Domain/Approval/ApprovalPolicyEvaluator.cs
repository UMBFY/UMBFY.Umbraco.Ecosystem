using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

/// <summary>
/// Pure approval requirement evaluation over an immutable ENV-07 plan.
/// Does not query Umbraco, HTTP, or persistence. Does not recalculate ENV-06 risk.
/// </summary>
public sealed class ApprovalPolicyEvaluator
{
    private const string RuleReasonPrefix = "DeployRule=";

    private readonly Func<ApprovalPolicy> _policy;

    public ApprovalPolicyEvaluator(ApprovalPolicy? policy = null)
        : this(() => policy ?? ApprovalPolicy.Default)
    {
    }

    /// <summary>Reads the policy on every use, so a change in settings applies without a restart.</summary>
    public ApprovalPolicyEvaluator(Func<ApprovalPolicy> policy)
    {
        _policy = Ensure.NotNull(policy, nameof(policy));
    }

    public ApprovalPolicy Policy => _policy();

    /// <summary>
    /// True when the request was made under a rule that let the person deploying approve it themselves, and the
    /// target has since been changed to need someone else.
    /// </summary>
    public static bool IsOutdatedBy(ApprovalRequest request, DeploymentRule current)
    {
        Ensure.NotNull(request, nameof(request));
        return current == DeploymentRule.Approval && RuleOf(request) != DeploymentRule.Approval;
    }

    /// <summary>The rule a request was made under. Requests from before there were rules needed approval.</summary>
    public static DeploymentRule RuleOf(ApprovalRequest request)
    {
        string? reason = Ensure.NotNull(request, nameof(request)).Requirement.Reasons
            .FirstOrDefault(r => r.StartsWith(RuleReasonPrefix, StringComparison.Ordinal));
        return reason is not null && Enum.TryParse(reason[RuleReasonPrefix.Length..], out DeploymentRule rule)
            ? rule
            : DeploymentRule.Approval;
    }

    public ApprovalRequirement Evaluate(PromotionPlan plan, DeploymentRule rule = DeploymentRule.Approval)
    {
        Ensure.NotNull(plan, nameof(plan));
        ApprovalPolicy policy = Policy;
        var reasons = new List<string>();
        bool destructive = plan.Summary.DestructiveSteps > 0 || plan.Steps.Any(s => s.Destructive);
        bool critical = plan.Summary.Critical > 0 || plan.Summary.OverallRisk == ImpactRiskLevel.Critical;
        bool highOrCritical = plan.Summary.OverallRisk is ImpactRiskLevel.High or ImpactRiskLevel.Critical;

        // Without the approval rule the person deploying answers for it: one approval, their own, still on record.
        bool byRule = rule != DeploymentRule.Approval;
        bool selfApproval = byRule || policy.RequesterCanApproveOwnPlan;
        int minimum = byRule ? 1 : policy.RequiredApprovalsFor(plan.Summary.OverallRisk, destructive);
        reasons.Add($"MinimumApprovals={minimum}");
        reasons.Add(RuleReasonPrefix + rule);

        if (destructive)
        {
            reasons.Add("DestructiveAcknowledgementRequired");
        }

        if (critical)
        {
            reasons.Add("CriticalAcknowledgementRequired");
        }

        if (highOrCritical)
        {
            reasons.Add($"RiskLevel={plan.Summary.OverallRisk}");
        }

        if (!selfApproval)
        {
            reasons.Add("SelfApprovalNotAllowed");
        }

        return new ApprovalRequirement(
            required: true,
            minimumApprovals: minimum,
            selfApprovalAllowed: selfApproval,
            destructiveAcknowledgementRequired: destructive,
            criticalAcknowledgementRequired: critical,
            reasons: reasons);
    }
}
