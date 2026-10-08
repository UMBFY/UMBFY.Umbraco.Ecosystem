using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact.Rules;

public sealed class DestructiveFieldRiskRule : IImpactRule
{
    public string Code => "DestructiveFields";

    public IReadOnlyList<RiskFactor> Evaluate(EnvironmentDifference difference, ImpactAnalysisContext context)
    {
        if (difference.State != DifferenceState.Modified)
        {
            return Array.Empty<RiskFactor>();
        }

        ImpactRiskPolicy policy = context.Policy;
        var factors = new List<RiskFactor>();
        IReadOnlyList<DestructiveChange> destructive = ChangeNatureClassifier.DetectDestructiveFieldChanges(difference);
        foreach (DestructiveChange change in destructive)
        {
            int contribution = change.Code switch
            {
                "CompositionRemoved" => policy.ContributionCompositionRemoved,
                "PropertyRemoved" => policy.ContributionPropertyRemoved,
                _ => policy.ContributionPropertyRemoved,
            };

            factors.Add(new RiskFactor(
                change.Code,
                contribution,
                change.Description,
                change.EvidencePath));
        }

        if (ChangeNatureClassifier.HasMandatoryTrueChange(difference))
        {
            FieldDifference? field = difference.FieldDifferences.FirstOrDefault(f =>
                f.Path.Contains("mandatory", StringComparison.OrdinalIgnoreCase));
            factors.Add(new RiskFactor(
                "MandatoryPropertyChange",
                policy.ContributionMandatoryChanged,
                "Property mandatory flag becomes required on the intended source state.",
                field?.Path));
        }

        return factors;
    }
}
