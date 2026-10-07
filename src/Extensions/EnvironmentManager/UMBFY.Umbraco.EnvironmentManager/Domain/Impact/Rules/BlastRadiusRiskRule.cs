using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact.Rules;

public sealed class BlastRadiusRiskRule : IImpactRule
{
    public string Code => "BlastRadius";

    public IReadOnlyList<RiskFactor> Evaluate(EnvironmentDifference difference, ImpactAnalysisContext context)
    {
        if (difference.State is DifferenceState.Unchanged or DifferenceState.Conflict)
        {
            return Array.Empty<RiskFactor>();
        }

        // Blast radius matters most for removals and modifications that can break dependents.
        if (difference.State is not (DifferenceState.Removed or DifferenceState.Modified))
        {
            return Array.Empty<RiskFactor>();
        }

        string key = difference.Target?.StableKey ?? difference.StableKey;
        DependencyTraversal.TraversalResult deps = context.GetDependents(key);
        ImpactRiskPolicy policy = context.Policy;
        var factors = new List<RiskFactor>();

        if (deps.Direct.Count > 0)
        {
            int contribution = Math.Min(
                policy.ContributionDirectDependentCap,
                deps.Direct.Count * policy.ContributionDirectDependentUnit);
            factors.Add(new RiskFactor(
                "DirectDependents",
                contribution,
                $"{deps.Direct.Count} direct dependent(s) reference this item.",
                string.Join(", ", deps.Direct.Take(policy.MaxDependentsReturned))));
        }

        if (deps.Transitive.Count > 0)
        {
            int contribution = Math.Min(
                policy.ContributionTransitiveDependentCap,
                deps.Transitive.Count * policy.ContributionTransitiveDependentUnit);
            factors.Add(new RiskFactor(
                "TransitiveDependents",
                contribution,
                $"{deps.Transitive.Count} item(s) are within the transitive blast radius.",
                string.Join(", ", deps.Transitive.Take(policy.MaxDependentsReturned))));
        }

        if (deps.CyclesEncountered.Count > 0)
        {
            factors.Add(new RiskFactor(
                "CycleInBlastRadius",
                policy.ContributionCycle,
                "Dependency cycle encountered while computing blast radius; automatic ordering may be unsafe.",
                deps.CyclesEncountered[0].ToString(),
                blocksAutomaticPlanning: true));
        }

        return factors;
    }
}
