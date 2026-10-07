namespace UMBFY.Umbraco.EnvironmentManager.Domain.Drift;

/// <summary>
/// Preliminary ENV-04 severity. Not full ENV-06 deployment impact analysis.
/// </summary>
public enum DriftSeverity
{
    Info = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4,
}
