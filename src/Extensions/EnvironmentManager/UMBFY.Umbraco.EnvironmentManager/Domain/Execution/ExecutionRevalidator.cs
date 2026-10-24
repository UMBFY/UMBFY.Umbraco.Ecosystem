using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

/// <summary>
/// Pure final revalidation before mutation. Controllers must not implement this logic.
/// Does not mutate environments. Does not recalculate plans.
/// </summary>
public sealed class ExecutionRevalidator
{
    private readonly ExecutionPolicy _policy;

    public ExecutionRevalidator(ExecutionPolicy? policy = null)
    {
        _policy = policy ?? ExecutionPolicy.Default;
    }

    public ExecutionPolicy Policy => _policy;

    public ExecutionValidationResult Validate(
        PromotionPlan plan,
        ExecutionEligibility eligibility,
        ApprovalRequest? approval,
        PlanFreshnessResult freshness,
        PreflightResult? preflight,
        ManagedEnvironment? targetEnvironment,
        bool targetHealthy,
        bool hasRequiredCapabilities,
        DeploymentLock? existingLock,
        Guid? requestingDeploymentId,
        bool productionConfirmed,
        DateTimeOffset nowUtc)
    {
        Ensure.NotNull(plan, nameof(plan));
        Ensure.NotNull(eligibility, nameof(eligibility));
        Ensure.NotNull(freshness, nameof(freshness));

        if (eligibility.Status != ExecutionEligibilityStatus.Eligible)
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.NotEligible, $"Eligibility:{eligibility.Status}");
        }

        if (!string.Equals(eligibility.PlanFingerprint, plan.PlanFingerprint, StringComparison.Ordinal))
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.PlanFingerprintMismatch, "PlanFingerprintMismatch");
        }

        if (approval is null)
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.ApprovalInvalid, "ApprovalMissing");
        }

        if (approval.Status != ApprovalRequestStatus.Approved)
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.ApprovalInvalid, $"ApprovalStatus:{approval.Status}");
        }

        if (!string.Equals(approval.PlanFingerprint, plan.PlanFingerprint, StringComparison.Ordinal))
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.PlanFingerprintMismatch, "ApprovalPlanFingerprintMismatch");
        }

        if (plan.Status is PlanStatus.Stale or PlanStatus.Superseded or PlanStatus.Blocked)
        {
            return ExecutionValidationResult.Fail(
                plan.Status == PlanStatus.Stale ? DeploymentFailureCode.PlanStale : DeploymentFailureCode.PlanInvalid,
                $"PlanStatus:{plan.Status}");
        }

        if (plan.Blockers.Count > 0)
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.PlanInvalid, "PlanBlocked");
        }

        if (freshness.State == FreshnessState.IdentityMismatch)
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.IdentityMismatch, freshness.Reason ?? "IdentityMismatch");
        }

        if (freshness.State is FreshnessState.SourceChanged or FreshnessState.TargetChanged or FreshnessState.BothChanged)
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.PlanStale, freshness.Reason ?? "PlanStale");
        }

        if (preflight is null || preflight.Status == PreflightStatus.Failed)
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.PreflightFailed, "PreflightFailed");
        }

        if (targetEnvironment is null || !targetEnvironment.IsEnabled)
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.PlanInvalid, "TargetEnvironmentUnavailable");
        }

        if (!targetHealthy)
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.PlanInvalid, "TargetUnhealthy");
        }

        if (!hasRequiredCapabilities)
        {
            return ExecutionValidationResult.Fail(DeploymentFailureCode.CapabilityUnsupported, "RequiredCapabilitiesMissing");
        }

        if (existingLock is not null
            && existingLock.DeploymentId != requestingDeploymentId
            && !existingLock.IsExpired(nowUtc))
        {
            return ExecutionValidationResult.Fail(
                DeploymentFailureCode.TargetLocked,
                "TargetDeploymentLocked",
                $"lockDeployment={existingLock.DeploymentId:D}");
        }

        if (_policy.RequireProductionConfirmation
            && targetEnvironment.Type == EnvironmentType.Production
            && !productionConfirmed)
        {
            return ExecutionValidationResult.Fail(
                DeploymentFailureCode.ProductionConfirmationRequired,
                "ProductionConfirmationRequired");
        }

        foreach (PromotionStep step in plan.Steps)
        {
            if (step.Operation == PlanOperation.NoOp)
            {
                continue;
            }

            // Composition rows are projections. The owning content type save applies them,
            // so they are not an independently supported mutation.
            if (step.Kind == SnapshotItemKind.Composition
                && step.Operation is PlanOperation.Create or PlanOperation.Update)
            {
                continue;
            }

            if (!MutationSupportMatrix.IsSupported(step.Kind, step.Operation))
            {
                return ExecutionValidationResult.Fail(
                    DeploymentFailureCode.CapabilityUnsupported,
                    $"Unsupported:{step.Kind}:{step.Operation}");
            }
        }

        return ExecutionValidationResult.Ok();
    }
}
