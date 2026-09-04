using UMBFY.Umbraco.ContentGuard.SafeDelete;

namespace UMBFY.Umbraco.ContentGuard.Policy;

public interface IContentGuardPolicyEvaluator
{
    ContentGuardDecisionKind EvaluateSafeDelete(
        SafeDeletePolicyMode policy,
        int totalDependencyCount,
        ContentGuardIndexTrust indexTrust);
}
