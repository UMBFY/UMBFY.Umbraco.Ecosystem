namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>Operational status of a persisted promotion plan (ENV-07). No Approved/Executing yet.</summary>
public enum PlanStatus
{
    Draft = 0,
    Ready = 1,
    Blocked = 2,
    Stale = 3,
    Superseded = 4,
}
