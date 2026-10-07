using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact.Rules;

public sealed class MissingRequiredDependencyRiskRule : IImpactRule
{
    public string Code => "MissingRequiredDependency";

    public IReadOnlyList<RiskFactor> Evaluate(EnvironmentDifference difference, ImpactAnalysisContext context)
    {
        if (difference.State is not (DifferenceState.Added or DifferenceState.Modified))
        {
            return Array.Empty<RiskFactor>();
        }

        ImpactRiskPolicy policy = context.Policy;
        var factors = new List<RiskFactor>();
        foreach (MissingDependency missing in context.GetMissingFor(difference.StableKey))
        {
            if (missing.Requirement != DependencyRequirement.Required)
            {
                continue;
            }

            bool supplied = context.ProjectedChangeSet.SuppliesDependency(
                missing.MissingStableKey,
                missing.MissingLogicalIdentity,
                null);

            if (supplied)
            {
                factors.Add(new RiskFactor(
                    "MissingDependencySatisfiedByChangeSet",
                    5,
                    $"Required dependency '{missing.MissingDisplayName ?? missing.MissingStableKey}' is missing on current target but supplied by the intended change set.",
                    missing.EvidencePath));
            }
            else
            {
                factors.Add(new RiskFactor(
                    "RequiredDependencyMissing",
                    policy.ContributionMissingRequiredDependency,
                    $"Required dependency '{missing.MissingDisplayName ?? missing.MissingStableKey}' is missing from target and is not represented by a safely resolvable accompanying change.",
                    missing.EvidencePath,
                    blocksAutomaticPlanning: true));
            }
        }

        return factors;
    }
}
