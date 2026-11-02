namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>
/// Whether ENV-07 can construct a promotion plan from this analysis.
/// Not approval, deploy safety, or authorization.
/// </summary>
public enum PlanningReadiness
{
    Ready = 0,
    ReadyWithWarnings = 1,
    Blocked = 2,
}
