using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>
/// Deterministic impact/risk rule. Order of registration must not affect final scores.
/// </summary>
public interface IImpactRule
{
    string Code { get; }

    IReadOnlyList<RiskFactor> Evaluate(EnvironmentDifference difference, ImpactAnalysisContext context);
}
