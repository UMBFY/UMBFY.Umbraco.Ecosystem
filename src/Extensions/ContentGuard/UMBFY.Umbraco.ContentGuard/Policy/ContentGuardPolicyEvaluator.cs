using UMBFY.Umbraco.ContentGuard.SafeDelete;

namespace UMBFY.Umbraco.ContentGuard.Policy;

public sealed class ContentGuardPolicyEvaluator : IContentGuardPolicyEvaluator
{
    public ContentGuardDecisionKind EvaluateSafeDelete(
        SafeDeletePolicyMode policy,
        int totalDependencyCount,
        ContentGuardIndexTrust indexTrust) =>
        EvaluateFindings(policy, totalDependencyCount, indexTrust);

    public ContentGuardDecisionKind EvaluateFindings(
        SafeDeletePolicyMode policy,
        int findingCount,
        ContentGuardIndexTrust indexTrust)
    {
        if (indexTrust is ContentGuardIndexTrust.Unhealthy or ContentGuardIndexTrust.Failed)
            return ContentGuardDecisionKind.Indeterminate;

        if (findingCount <= 0)
            return ContentGuardDecisionKind.Safe;

        return policy switch
        {
            SafeDeletePolicyMode.Warn => ContentGuardDecisionKind.Warning,
            SafeDeletePolicyMode.RequireConfirmation => ContentGuardDecisionKind.RequiresConfirmation,
            SafeDeletePolicyMode.Block => ContentGuardDecisionKind.Blocked,
            _ => ContentGuardDecisionKind.Blocked,
        };
    }
}
