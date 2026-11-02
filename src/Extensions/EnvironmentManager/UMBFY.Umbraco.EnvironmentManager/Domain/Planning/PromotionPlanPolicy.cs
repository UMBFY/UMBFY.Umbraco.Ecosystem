namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>Centralized deterministic planning policy (v1).</summary>
public sealed class PromotionPlanPolicy
{
    public static PromotionPlanPolicy Default { get; } = new();

    public string PolicyVersion { get; init; } = PromotionPlanPolicyVersion.CurrentLabel;

    /// <summary>When true, automatically include required accompanying Added dependencies from the same comparison.</summary>
    public bool AutoIncludeRequiredAccompanyingChanges { get; init; } = true;

    public int MaxSteps { get; init; } = 10_000;

    public int MaxClosureDepth { get; init; } = 32;

    /// <summary>
    /// Deterministic operation precedence for independent steps (tie-break only).
    /// Create → Update → Delete. Dependency edges remain authoritative.
    /// </summary>
    public int OperationPrecedence(PlanOperation operation) =>
        operation switch
        {
            PlanOperation.Create => 0,
            PlanOperation.Update => 1,
            PlanOperation.Delete => 2,
            _ => 9,
        };
}
