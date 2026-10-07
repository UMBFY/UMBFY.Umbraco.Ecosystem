using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact.Rules;

public sealed class DependencyResolutionRiskRule : IImpactRule
{
    public string Code => "DependencyResolution";

    public IReadOnlyList<RiskFactor> Evaluate(EnvironmentDifference difference, ImpactAnalysisContext context)
    {
        if (difference.State is DifferenceState.Unchanged or DifferenceState.Removed)
        {
            return Array.Empty<RiskFactor>();
        }

        ImpactRiskPolicy policy = context.Policy;
        var factors = new List<RiskFactor>();
        foreach (DependencyEdge edge in context.SourceGraph.GetDependencies(difference.StableKey))
        {
            if (edge.Resolution == DependencyResolution.Ambiguous)
            {
                factors.Add(new RiskFactor(
                    "AmbiguousDependency",
                    policy.ContributionAmbiguousDependency,
                    $"Dependency reference is ambiguous: {edge.ToDisplayName ?? edge.ToStableKey}.",
                    edge.EvidencePath,
                    blocksAutomaticPlanning: true));
            }
            else if (edge.Resolution == DependencyResolution.Invalid)
            {
                factors.Add(new RiskFactor(
                    "InvalidDependency",
                    policy.ContributionInvalidDependency,
                    $"Dependency reference is invalid: {edge.Detail ?? edge.ToStableKey}.",
                    edge.EvidencePath,
                    blocksAutomaticPlanning: true));
            }
            else if (edge.Resolution == DependencyResolution.Unsupported
                     && edge.Requirement == DependencyRequirement.Required)
            {
                factors.Add(new RiskFactor(
                    "UnsupportedRequiredDependency",
                    policy.ContributionUnknown,
                    "Required dependency semantics are unsupported and cannot be evaluated safely.",
                    edge.EvidencePath,
                    blocksAutomaticPlanning: true));
            }
        }

        return factors;
    }
}
