namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>Centralized deterministic scoring thresholds (policy v1).</summary>
public sealed class ImpactRiskPolicy
{
    public static ImpactRiskPolicy Default { get; } = new();

    public string PolicyVersion { get; init; } = ImpactRiskPolicyVersion.CurrentLabel;

    public int InfoMax { get; init; } = 19;
    public int LowMax { get; init; } = 39;
    public int MediumMax { get; init; } = 59;
    public int HighMax { get; init; } = 79;

    public int MaxScore { get; init; } = 100;
    public int MaxTraversalDepth { get; init; } = 32;
    public int MaxDependentsReturned { get; init; } = 200;
    public int MaxRiskFactors { get; init; } = 50;

    public int DirectDependentMediumThreshold { get; init; } = 2;
    public int DirectDependentHighThreshold { get; init; } = 5;
    public int TransitiveDependentMediumThreshold { get; init; } = 5;
    public int TransitiveDependentHighThreshold { get; init; } = 15;

    public int ContributionAdditiveBase { get; init; } = 10;
    public int ContributionModificationBase { get; init; } = 20;
    public int ContributionRemovalBase { get; init; } = 30;
    public int ContributionPropertyRemoved { get; init; } = 25;
    public int ContributionCompositionRemoved { get; init; } = 30;
    public int ContributionMandatoryChanged { get; init; } = 15;
    public int ContributionMissingRequiredDependency { get; init; } = 40;
    public int ContributionConflict { get; init; } = 90;
    public int ContributionUnknown { get; init; } = 70;
    public int ContributionInvalidDependency { get; init; } = 80;
    public int ContributionAmbiguousDependency { get; init; } = 60;
    public int ContributionCycle { get; init; } = 50;
    public int ContributionDirectDependentUnit { get; init; } = 5;
    public int ContributionTransitiveDependentUnit { get; init; } = 2;
    public int ContributionDirectDependentCap { get; init; } = 25;
    public int ContributionTransitiveDependentCap { get; init; } = 20;

    public ImpactRiskLevel LevelForScore(int score)
    {
        score = Math.Clamp(score, 0, MaxScore);
        if (score <= InfoMax)
        {
            return ImpactRiskLevel.Info;
        }

        if (score <= LowMax)
        {
            return ImpactRiskLevel.Low;
        }

        if (score <= MediumMax)
        {
            return ImpactRiskLevel.Medium;
        }

        if (score <= HighMax)
        {
            return ImpactRiskLevel.High;
        }

        return ImpactRiskLevel.Critical;
    }
}
