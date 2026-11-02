using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>
/// Pure read-only preflight checks against known plan + freshness state.
/// Never mutates environments.
/// </summary>
public static class PlanPreflightEngine
{
    public static PreflightResult Run(
        PromotionPlan plan,
        PlanFreshnessResult freshness,
        DateTimeOffset? checkedUtc = null)
    {
        Ensure.NotNull(plan, nameof(plan));
        Ensure.NotNull(freshness, nameof(freshness));

        var checks = new List<PreflightCheck>();
        var warnings = new List<PlanWarning>();
        var blockers = new List<PlanBlocker>();

        // Identity
        if (freshness.State == FreshnessState.IdentityMismatch)
        {
            checks.Add(new PreflightCheck(
                "EnvironmentIdentity",
                "Environment identity",
                PreflightStatus.Failed,
                freshness.Reason ?? "Target identity mismatch."));
            blockers.Add(new PlanBlocker(
                "IdentityMismatch",
                freshness.Reason ?? "Target environment identity no longer matches the plan.",
                evidence: $"{freshness.PlannedTargetIdentity} → {freshness.CurrentTargetIdentity}"));
        }
        else
        {
            checks.Add(new PreflightCheck(
                "EnvironmentIdentity",
                "Environment identity",
                PreflightStatus.Passed,
                "Source and target identities match the plan baseline."));
        }

        // Source freshness
        if (freshness.State is FreshnessState.SourceChanged or FreshnessState.BothChanged)
        {
            checks.Add(new PreflightCheck(
                "SourceFreshness",
                "Source freshness",
                PreflightStatus.Failed,
                "Source snapshot fingerprint differs from the plan baseline."));
            blockers.Add(new PlanBlocker("SourceChanged", "Source has changed since this plan was created. Create a new plan."));
        }
        else
        {
            checks.Add(new PreflightCheck(
                "SourceFreshness",
                "Source freshness",
                PreflightStatus.Passed,
                "Source snapshot fingerprint matches the plan baseline."));
        }

        // Target freshness
        if (freshness.State is FreshnessState.TargetChanged or FreshnessState.BothChanged)
        {
            checks.Add(new PreflightCheck(
                "TargetFreshness",
                "Target freshness",
                PreflightStatus.Failed,
                "Target snapshot fingerprint differs from the plan baseline."));
            blockers.Add(new PlanBlocker("TargetChanged", "Target has changed since this plan was created. Create a new plan."));
        }
        else if (freshness.State != FreshnessState.IdentityMismatch)
        {
            checks.Add(new PreflightCheck(
                "TargetFreshness",
                "Target freshness",
                PreflightStatus.Passed,
                "Target snapshot fingerprint matches the plan baseline."));
        }

        // Plan blockers
        if (plan.Status == PlanStatus.Blocked || plan.Blockers.Count > 0)
        {
            checks.Add(new PreflightCheck(
                "Dependencies",
                "Dependencies",
                PreflightStatus.Failed,
                $"{plan.Blockers.Count} planning blocker(s) present."));
            blockers.AddRange(plan.Blockers);
        }
        else
        {
            checks.Add(new PreflightCheck(
                "Dependencies",
                "Dependencies",
                PreflightStatus.Passed,
                "No planning dependency blockers."));
        }

        // Ordering
        bool orderingOk = plan.Steps.Select((s, i) => s.Sequence == i + 1).All(x => x)
                          || plan.Steps.Count == 0;
        checks.Add(new PreflightCheck(
            "Ordering",
            "Step ordering",
            orderingOk ? PreflightStatus.Passed : PreflightStatus.Failed,
            orderingOk ? "Step sequence is contiguous and deterministic." : "Step sequence is inconsistent."));
        if (!orderingOk)
        {
            blockers.Add(new PlanBlocker("OrderingInvalid", "Plan step sequence is inconsistent."));
        }

        // Preconditions present
        bool preOk = plan.Steps.All(s => s.Preconditions.Count > 0) || plan.Steps.Count == 0;
        checks.Add(new PreflightCheck(
            "Preconditions",
            "Preconditions",
            preOk ? PreflightStatus.Passed : PreflightStatus.Failed,
            preOk ? "All steps carry explicit preconditions." : "One or more steps lack preconditions."));

        // Destructive warnings
        int destructive = plan.Steps.Count(s => s.Destructive);
        if (destructive > 0)
        {
            checks.Add(new PreflightCheck(
                "DestructiveChanges",
                "Destructive changes",
                PreflightStatus.PassedWithWarnings,
                $"{destructive} destructive step(s) present."));
            warnings.Add(new PlanWarning(
                "DestructiveSteps",
                $"{destructive} destructive step(s) are included in this plan.",
                ImpactRiskLevel.High));
        }
        else
        {
            checks.Add(new PreflightCheck(
                "DestructiveChanges",
                "Destructive changes",
                PreflightStatus.Passed,
                "No destructive steps."));
        }

        // Preserve plan warnings
        warnings.AddRange(plan.Warnings);

        // Stale plan status
        if (plan.Status == PlanStatus.Stale)
        {
            blockers.Add(new PlanBlocker(
                "PlanStale",
                plan.StaleReason ?? "Plan is stale and must be regenerated."));
        }

        PreflightStatus status;
        if (blockers.Count > 0 || checks.Any(c => c.Status == PreflightStatus.Failed))
        {
            status = PreflightStatus.Failed;
        }
        else if (warnings.Count > 0 || checks.Any(c => c.Status == PreflightStatus.PassedWithWarnings))
        {
            status = PreflightStatus.PassedWithWarnings;
        }
        else
        {
            status = PreflightStatus.Passed;
        }

        return new PreflightResult(
            plan.Id,
            status,
            checkedUtc ?? DateTimeOffset.UtcNow,
            checks,
            warnings
                .GroupBy(w => w.Code + "|" + w.Message, StringComparer.Ordinal)
                .Select(g => g.First())
                .OrderBy(w => w.Code, StringComparer.Ordinal)
                .ToArray(),
            blockers
                .GroupBy(b => b.Code + "|" + b.Message, StringComparer.Ordinal)
                .Select(g => g.First())
                .OrderBy(b => b.Code, StringComparer.Ordinal)
                .ToArray());
    }
}
