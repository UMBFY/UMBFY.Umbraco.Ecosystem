using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.EnvironmentManager.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// ENV-10 read-only post-promotion verification.
/// Captures a fresh ENV-02 target snapshot and proves managed destination state independently
/// of ENV-09 step statuses. Never mutates schema and never accepts client expected state.
/// </summary>
public sealed class EnvironmentDeploymentVerificationService : IEnvironmentDeploymentVerificationService
{
    private readonly IEnvironmentPromotionExecutionService _deployments;
    private readonly IEnvironmentPromotionPlanService _plans;
    private readonly IPromotionPlanStore _planStore;
    private readonly ISnapshotStore _snapshots;
    private readonly ISnapshotCaptureService _capture;
    private readonly EnvironmentRegistryService _registry;
    private readonly DependencyAnalysisEngine _dependencies;
    private readonly DeploymentVerificationEngine _engine;
    private readonly IVerificationStore _store;
    private readonly SnapshotIntegrityValidator _integrity;
    private readonly ILogger<EnvironmentDeploymentVerificationService> _logger;

    public EnvironmentDeploymentVerificationService(
        IEnvironmentPromotionExecutionService deployments,
        IEnvironmentPromotionPlanService plans,
        IPromotionPlanStore planStore,
        ISnapshotStore snapshots,
        ISnapshotCaptureService capture,
        EnvironmentRegistryService registry,
        DependencyAnalysisEngine dependencies,
        IVerificationStore store,
        SnapshotIntegrityValidator integrity,
        ILogger<EnvironmentDeploymentVerificationService> logger,
        DeploymentVerificationEngine? engine = null)
    {
        _deployments = Ensure.NotNull(deployments, nameof(deployments));
        _plans = Ensure.NotNull(plans, nameof(plans));
        _planStore = Ensure.NotNull(planStore, nameof(planStore));
        _snapshots = Ensure.NotNull(snapshots, nameof(snapshots));
        _capture = Ensure.NotNull(capture, nameof(capture));
        _registry = Ensure.NotNull(registry, nameof(registry));
        _dependencies = Ensure.NotNull(dependencies, nameof(dependencies));
        _store = Ensure.NotNull(store, nameof(store));
        _integrity = Ensure.NotNull(integrity, nameof(integrity));
        _logger = Ensure.NotNull(logger, nameof(logger));
        _engine = engine ?? new DeploymentVerificationEngine();
    }

    public async Task<DeploymentVerification> VerifyAsync(
        Guid deploymentId,
        string actor,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        DateTimeOffset started = DateTimeOffset.UtcNow;

        Deployment deployment = await _deployments.GetAsync(deploymentId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Deployment '{deploymentId:D}' was not found.");

        PromotionPlan? plan = await _plans.GetAsync(deployment.PlanId, cancellationToken).ConfigureAwait(false)
            ?? await _planStore.GetByIdAsync(deployment.PlanId, cancellationToken).ConfigureAwait(false);
        if (plan is null)
        {
            throw new InvalidOperationException($"Plan '{deployment.PlanId:D}' was not found for verification.");
        }

        EnvironmentSnapshot? plannedBaseline = await _snapshots
            .GetBySnapshotIdAsync(deployment.TargetSnapshotId, cancellationToken)
            .ConfigureAwait(false);
        if (plannedBaseline is null || plannedBaseline.Status != SnapshotCaptureStatus.Completed)
        {
            DeploymentVerification failedBaseline = BuildFailed(
                deployment, plan, actor, started,
                VerificationFailureCode.BaselineSnapshotMissing,
                "Planned target baseline snapshot is missing or incomplete.");
            return await _store.SaveAsync(failedBaseline, cancellationToken).ConfigureAwait(false);
        }

        ManagedEnvironment? target = await _registry.GetAsync(deployment.TargetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        string? currentIdentity = target?.Connection.VerifiedRemoteIdentity
            ?? target?.Connection.ExpectedRemoteIdentity
            ?? deployment.TargetRemoteIdentity;

        EnvironmentSnapshot observed;
        try
        {
            observed = await _capture
                .CaptureAsync(deployment.TargetEnvironmentId, plannedBaseline.Scope, actor.Trim(), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ENV-10 snapshot capture failed for deployment {DeploymentId}", deploymentId);
            DeploymentVerification failedCapture = BuildFailed(
                deployment, plan, actor, started,
                VerificationFailureCode.SnapshotCaptureFailed,
                "SnapshotCaptureFailed");
            return await _store.SaveAsync(failedCapture, cancellationToken).ConfigureAwait(false);
        }

        if (observed.Status != SnapshotCaptureStatus.Completed)
        {
            DeploymentVerification failedIncomplete = BuildFailed(
                deployment, plan, actor, started,
                VerificationFailureCode.SnapshotIncomplete,
                observed.ErrorCode ?? "Observed snapshot incomplete.",
                plannedBaseline,
                observed);
            return await _store.SaveAsync(failedIncomplete, cancellationToken).ConfigureAwait(false);
        }

        if (target is null)
        {
            DeploymentVerification failedTarget = BuildFailed(
                deployment, plan, actor, started,
                VerificationFailureCode.TargetIdentityMismatch,
                "Target environment registration not found.",
                plannedBaseline,
                observed);
            return await _store.SaveAsync(failedTarget, cancellationToken).ConfigureAwait(false);
        }

        SnapshotIntegrityValidator.ValidationResult integrity = _integrity.Validate(
            observed,
            target,
            expectedRemoteIdentity: deployment.TargetRemoteIdentity);
        if (!integrity.IsValid)
        {
            DeploymentVerification failedIntegrity = BuildFailed(
                deployment, plan, actor, started,
                VerificationFailureCode.SnapshotIntegrityFailed,
                integrity.ErrorCode ?? "SnapshotIntegrityFailed",
                plannedBaseline,
                observed);
            return await _store.SaveAsync(failedIntegrity, cancellationToken).ConfigureAwait(false);
        }

        EnvironmentSnapshot? sourceSnapshot = await _snapshots
            .GetBySnapshotIdAsync(deployment.SourceSnapshotId, cancellationToken)
            .ConfigureAwait(false);

        DependencyAnalysis observedDeps = _dependencies.AnalyzeSnapshot(observed);

        DeploymentVerification result = _engine.Verify(
            deployment,
            plan,
            plannedBaseline,
            observed,
            sourceSnapshot,
            observedDeps,
            currentIdentity,
            actor.Trim(),
            startedUtc: started);

        _logger.LogInformation(
            "ENV-10 verification {VerificationId} deployment={DeploymentId} status={Status} matched={Matched}/{Total} unexpected={Unexpected} deps={Deps}",
            result.Id,
            deployment.Id,
            result.Status,
            result.Summary.Matched,
            result.Summary.TotalPlannedSteps,
            result.Summary.UnexpectedAdded + result.Summary.UnexpectedModified + result.Summary.UnexpectedRemoved,
            result.Summary.DependencyIssues);

        return await _store.SaveAsync(result, cancellationToken).ConfigureAwait(false);
    }

    public Task<DeploymentVerification?> GetAsync(Guid verificationId, CancellationToken cancellationToken = default) =>
        _store.GetByIdAsync(verificationId, cancellationToken);

    public Task<IReadOnlyList<DeploymentVerification>> ListForDeploymentAsync(
        Guid deploymentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        _store.ListForDeploymentAsync(deploymentId, skip, take, cancellationToken);

    public async Task<IReadOnlyList<StepVerification>> GetStepsAsync(
        Guid verificationId,
        CancellationToken cancellationToken = default)
    {
        DeploymentVerification? v = await _store.GetByIdAsync(verificationId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Verification '{verificationId:D}' was not found.");
        return v.StepVerifications;
    }

    public async Task<IReadOnlyList<VerificationFinding>> GetFindingsAsync(
        Guid verificationId,
        CancellationToken cancellationToken = default)
    {
        DeploymentVerification? v = await _store.GetByIdAsync(verificationId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Verification '{verificationId:D}' was not found.");
        return v.Findings;
    }

    private static DeploymentVerification BuildFailed(
        Deployment deployment,
        PromotionPlan plan,
        string actor,
        DateTimeOffset started,
        VerificationFailureCode code,
        string message,
        EnvironmentSnapshot? plannedBaseline = null,
        EnvironmentSnapshot? observed = null)
    {
        var summary = new VerificationSummary(deployment.Steps.Count, 0, 0, 0, deployment.Steps.Count, 0, 0, 0, 0, 0, 0, 1);
        var findings = new[]
        {
            new VerificationFinding(code.ToString(), VerificationFindingSeverity.Critical, null, null, null, null, null, message),
        };
        string fp = VerificationFingerprint.Compute(
            VerificationSchemaVersion.CurrentLabel,
            VerificationPolicyVersion.CurrentLabel,
            deployment.DeploymentFingerprint,
            plan.PlanFingerprint,
            plan.ExpectedTargetStateDescriptor,
            observed?.StateFingerprint ?? string.Empty,
            VerificationStatus.Failed,
            summary,
            Array.Empty<StepVerification>(),
            Array.Empty<UnexpectedChange>(),
            findings);

        return new DeploymentVerification(
            Guid.NewGuid(),
            deployment.Id,
            deployment.DeploymentFingerprint,
            plan.Id,
            plan.PlanFingerprint,
            deployment.SourceEnvironmentId,
            deployment.TargetEnvironmentId,
            deployment.TargetRemoteIdentity,
            plannedBaseline?.SnapshotId ?? deployment.TargetSnapshotId,
            plannedBaseline?.StateFingerprint ?? deployment.TargetSnapshotFingerprint,
            observed?.SnapshotId,
            observed?.StateFingerprint,
            plan.ExpectedTargetStateDescriptor,
            VerificationSchemaVersion.CurrentLabel,
            VerificationPolicyVersion.CurrentLabel,
            VerificationStatus.Failed,
            actor.Trim(),
            started,
            observed?.CapturedUtc,
            DateTimeOffset.UtcNow,
            Array.Empty<StepVerification>(),
            Array.Empty<UnexpectedChange>(),
            findings,
            summary,
            fp,
            code,
            message);
    }
}
