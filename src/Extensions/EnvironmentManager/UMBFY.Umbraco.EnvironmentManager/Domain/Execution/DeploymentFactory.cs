using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

/// <summary>Pure factory for deployments from an immutable ENV-07 plan. Never accepts client steps.</summary>
public sealed class DeploymentFactory
{
    private readonly ExecutionPolicy _policy;

    public DeploymentFactory(ExecutionPolicy? policy = null)
    {
        _policy = policy ?? ExecutionPolicy.Default;
    }

    public Deployment Create(
        PromotionPlan plan,
        Guid? approvalRequestId,
        string startedBy,
        bool productionConfirmed = false,
        Guid? deploymentId = null,
        DateTimeOffset? startedUtc = null)
    {
        Ensure.NotNull(plan, nameof(plan));
        Ensure.NotEmpty(startedBy, nameof(startedBy));

        Guid id = deploymentId ?? Guid.NewGuid();
        DateTimeOffset utc = startedUtc ?? DateTimeOffset.UtcNow;
        string targetIdentity = plan.TargetRemoteIdentity ?? plan.TargetEnvironmentId.ToString("D");
        string fingerprint = DeploymentFingerprint.Compute(
            DeploymentSchemaVersion.CurrentLabel,
            _policy.PolicyVersion,
            plan.Id,
            plan.PlanFingerprint,
            targetIdentity,
            plan.Steps.OrderBy(s => s.Sequence).Select(s => s.Fingerprint));

        DeploymentStep[] steps = plan.Steps
            .OrderBy(s => s.Sequence)
            .Select(s => new DeploymentStep(
                Guid.NewGuid(),
                id,
                s.Id,
                s.Fingerprint,
                s.Sequence,
                s.Operation,
                s.Kind,
                // Prefer stable key identities (kind:guid). LogicalIdentity is kind:alias and must not be the
                // sole runtime locator — adapters resolve GUIDs and raw aliases separately.
                s.SourceIdentity ?? s.TargetIdentity ?? s.DifferenceStableKey,
                s.DisplayName,
                DeploymentStepStatus.Pending))
            .ToArray();

        var requested = new DeploymentEvent(
            Guid.NewGuid(),
            DeploymentEventKind.DeploymentRequested,
            startedBy.Trim(),
            utc,
            id,
            plan.Id,
            plan.PlanFingerprint,
            plan.TargetEnvironmentId,
            approvalRequestId);

        return new Deployment(
            id,
            plan.Id,
            plan.PlanFingerprint,
            approvalRequestId,
            plan.SourceEnvironmentId,
            plan.TargetEnvironmentId,
            plan.SourceSnapshotId,
            plan.TargetSnapshotId,
            plan.SourceSnapshotFingerprint,
            plan.TargetSnapshotFingerprint,
            plan.TargetRemoteIdentity,
            DeploymentStatus.Pending,
            startedBy.Trim(),
            utc,
            completedUtc: null,
            DeploymentSchemaVersion.CurrentLabel,
            _policy.PolicyVersion,
            fingerprint,
            steps,
            [requested],
            productionConfirmed: productionConfirmed);
    }
}
