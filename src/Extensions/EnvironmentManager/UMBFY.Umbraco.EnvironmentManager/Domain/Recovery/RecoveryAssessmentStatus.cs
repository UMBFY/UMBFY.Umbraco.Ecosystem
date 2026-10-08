namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

public enum RecoveryAssessmentStatus
{
    Eligible = 0,
    EligibleWithWarnings = 1,
    Blocked = 2,
    Incomplete = 3,
    Failed = 4,
}
