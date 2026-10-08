namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

public enum RecoveryPlanStatus
{
    Draft = 0,
    Ready = 1,
    Blocked = 2,
    Approved = 3,
    Stale = 4,
    Superseded = 5,
    Failed = 6,
}
