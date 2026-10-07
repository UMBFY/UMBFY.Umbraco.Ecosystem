using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>Read-only preflight validation result. Never executes mutations.</summary>
public sealed class PreflightResult
{
    public PreflightResult(
        Guid planId,
        PreflightStatus status,
        DateTimeOffset checkedUtc,
        IReadOnlyList<PreflightCheck> checks,
        IReadOnlyList<PlanWarning> warnings,
        IReadOnlyList<PlanBlocker> blockers)
    {
        PlanId = planId;
        Status = status;
        CheckedUtc = checkedUtc;
        Checks = Ensure.NotNull(checks, nameof(checks)).ToArray();
        Warnings = Ensure.NotNull(warnings, nameof(warnings)).ToArray();
        Blockers = Ensure.NotNull(blockers, nameof(blockers)).ToArray();
    }

    public Guid PlanId { get; }
    public PreflightStatus Status { get; }
    public DateTimeOffset CheckedUtc { get; }
    public IReadOnlyList<PreflightCheck> Checks { get; }
    public IReadOnlyList<PlanWarning> Warnings { get; }
    public IReadOnlyList<PlanBlocker> Blockers { get; }
}
