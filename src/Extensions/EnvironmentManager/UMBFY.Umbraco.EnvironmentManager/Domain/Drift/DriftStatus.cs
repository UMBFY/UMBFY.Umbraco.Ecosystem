namespace UMBFY.Umbraco.EnvironmentManager.Domain.Drift;

/// <summary>Environment/check-level drift status.</summary>
public enum DriftStatus
{
    Clean = 0,
    Drifted = 1,
    Conflict = 2,
    Unknown = 3,
    Failed = 4,
}
