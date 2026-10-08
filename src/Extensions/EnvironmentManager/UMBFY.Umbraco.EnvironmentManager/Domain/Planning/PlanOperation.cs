namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>Intended mutation semantics for a promotion step. No generic Sync.</summary>
public enum PlanOperation
{
    Create = 0,
    Update = 1,
    Delete = 2,
    NoOp = 3,
}
