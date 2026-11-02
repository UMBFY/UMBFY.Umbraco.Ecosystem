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
    private readonly ApprovalPolicy _policy;

    public ApprovalPolicyEvaluator(ApprovalPolicy? policy = null)
    {
        _policy = policy ?? ApprovalPolicy.Default;
    }

    public ApprovalPolicy Policy => _policy;

    public ApprovalRequirement Evaluate(PromotionPlan plan)
    {
        Ensure.NotNull(plan, nameof(plan));
        var reasons = new List<string>();
        bool destructive = plan.Summary.DestructiveSteps > 0 || plan.Steps.Any(s => s.Destructive);
        bool critical = plan.Summary.Critical > 0 || plan.Summary.OverallRisk == ImpactRiskLevel.Critical;
        bool highOrCritical = plan.Summary.OverallRisk is ImpactRiskLevel.High or ImpactRiskLevel.Critical;

        int minimum = _policy.RequiredApprovalsFor(plan.Summary.OverallRisk, destructive);
        reasons.Add($"MinimumApprovals={minimum}");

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

        if (!_policy.RequesterCanApproveOwnPlan)
        {
            reasons.Add("SelfApprovalNotAllowed");
        }

        return new ApprovalRequirement(
            required: true,
            minimumApprovals: minimum,
            selfApprovalAllowed: _policy.RequesterCanApproveOwnPlan,
            destructiveAcknowledgementRequired: destructive,
            criticalAcknowledgementRequired: critical,
            reasons: reasons);
    }
}
