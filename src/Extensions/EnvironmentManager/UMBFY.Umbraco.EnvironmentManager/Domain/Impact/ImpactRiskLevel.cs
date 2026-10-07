namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>Explainable risk level derived from a bounded 0–100 score.</summary>
public enum ImpactRiskLevel
{
    Info = 0,
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4,
}
