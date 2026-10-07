using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact.Rules;

/// <summary>
/// Surfaces active target drift as advisory context only — does not inflate scores.
/// </summary>
public sealed class DriftContextRiskRule : IImpactRule
{
    public string Code => "DriftContext";

    public IReadOnlyList<RiskFactor> Evaluate(EnvironmentDifference difference, ImpactAnalysisContext context)
    {
        if (!context.TargetHasActiveDrift || difference.State == DifferenceState.Unchanged)
        {
            return Array.Empty<RiskFactor>();
        }

        return
        [
            new RiskFactor(
                "TargetHasActiveDrift",
                0,
                "Target currently has active drift relative to its baseline (context only)."),
        ];
    }
}
