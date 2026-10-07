using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact.Rules;

public sealed class ChangeNatureRiskRule : IImpactRule
{
    public string Code => "ChangeNature";

    public IReadOnlyList<RiskFactor> Evaluate(EnvironmentDifference difference, ImpactAnalysisContext context)
    {
        ImpactRiskPolicy policy = context.Policy;
        return difference.State switch
        {
            DifferenceState.Added =>
            [
                new RiskFactor(
                    "AdditiveBase",
                    policy.ContributionAdditiveBase,
                    "Change creates an item not currently present on the target."),
            ],
            DifferenceState.Modified =>
            [
                new RiskFactor(
                    "ModificationBase",
                    policy.ContributionModificationBase,
                    "Existing item semantic state differs between source and target."),
            ],
            DifferenceState.Removed =>
            [
                new RiskFactor(
                    "RemovalBase",
                    policy.ContributionRemovalBase,
                    "Item present on target is absent from source (intended removal).",
                    evidence: difference.StableKey),
            ],
            DifferenceState.Conflict =>
            [
                new RiskFactor(
                    "Conflict",
                    policy.ContributionConflict,
                    "Impact cannot be safely determined because identity resolution is ambiguous.",
                    evidence: difference.Conflict?.Code,
                    blocksAutomaticPlanning: true),
            ],
            DifferenceState.Unknown =>
            [
                new RiskFactor(
                    "UnknownImpact",
                    policy.ContributionUnknown,
                    "Impact cannot safely be determined for this difference.",
                    blocksAutomaticPlanning: true),
            ],
            _ => Array.Empty<RiskFactor>(),
        };
    }
}
