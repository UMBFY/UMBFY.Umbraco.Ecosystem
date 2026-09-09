using UMBFY.Umbraco.ContentGuard.SafeDelete;

namespace UMBFY.Umbraco.ContentGuard.Policy;

public interface IContentGuardPolicyEvaluator
{
    ContentGuardDecisionKind EvaluateSafeDelete(
        SafeDeletePolicyMode policy,
        int totalDependencyCount,
        ContentGuardIndexTrust indexTrust);

    /// <summary>
    /// Shared severity mapping for finding-based guards (Publish Guard, future Health).
    /// </summary>
    ContentGuardDecisionKind EvaluateFindings(
        SafeDeletePolicyMode policy,
        int findingCount,
        ContentGuardIndexTrust indexTrust);
}
