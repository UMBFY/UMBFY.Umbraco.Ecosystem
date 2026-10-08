namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

public sealed class RecoveryAssessmentSummary
{
    public RecoveryAssessmentSummary(
        int appliedCount,
        int unappliedCount,
        int subsequentCount,
        int conflictCount,
        int blockingCount,
        int warningCount,
        int recommendedStepCount)
    {
        AppliedCount = Math.Max(0, appliedCount);
        UnappliedCount = Math.Max(0, unappliedCount);
        SubsequentCount = Math.Max(0, subsequentCount);
        ConflictCount = Math.Max(0, conflictCount);
        BlockingCount = Math.Max(0, blockingCount);
        WarningCount = Math.Max(0, warningCount);
        RecommendedStepCount = Math.Max(0, recommendedStepCount);
    }

    public int AppliedCount { get; }
    public int UnappliedCount { get; }
    public int SubsequentCount { get; }
    public int ConflictCount { get; }
    public int BlockingCount { get; }
    public int WarningCount { get; }
    public int RecommendedStepCount { get; }
}
