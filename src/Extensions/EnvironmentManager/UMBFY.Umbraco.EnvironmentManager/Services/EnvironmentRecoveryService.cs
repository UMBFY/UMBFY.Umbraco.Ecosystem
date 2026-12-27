using System.Diagnostics;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.EnvironmentManager.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// ENV-11 recovery orchestration: assess → plan → approve → execute → verify.
/// Never accepts client-supplied recovery steps.
/// </summary>
public sealed class EnvironmentRecoveryService : IEnvironmentRecoveryService
{
    private readonly IEnvironmentPromotionExecutionService _deployments;
    private readonly IEnvironmentPromotionPlanService _plans;
    private readonly IPromotionPlanStore _planStore;
    private readonly ISnapshotStore _snapshots;
    private readonly ISnapshotCaptureService _capture;
    private readonly EnvironmentRegistryService _registry;
    private readonly DependencyAnalysisEngine _dependencies;
    private readonly IVerificationStore _verifications;
    private readonly SnapshotIntegrityValidator _integrity;
    private readonly ISchemaMutationAdapter _mutations;
    private readonly TargetStepApplier _applier;
    private readonly IDeploymentStore _deploymentStore;
    private readonly IRecoveryAssessmentStore _assessmentStore;
    private readonly IRecoveryPlanStore _recoveryPlanStore;
    private readonly IRecoveryExecutionStore _executionStore;
    private readonly IRecoveryApprovalStore _approvalStore;
    private readonly RecoveryAssessmentEngine _assessmentEngine;
    private readonly RecoveryPlanEngine _planEngine;
    private readonly RecoveryVerificationEngine _verificationEngine;
    private readonly ExecutionPolicy _policy;
    private readonly ILogger<EnvironmentRecoveryService> _logger;

    public EnvironmentRecoveryService(
        IEnvironmentPromotionExecutionService deployments,
        IEnvironmentPromotionPlanService plans,
        IPromotionPlanStore planStore,
        ISnapshotStore snapshots,
        ISnapshotCaptureService capture,
        EnvironmentRegistryService registry,
        DependencyAnalysisEngine dependencies,
        IVerificationStore verifications,
        SnapshotIntegrityValidator integrity,
        ISchemaMutationAdapter mutations,
        TargetStepApplier applier,
        IDeploymentStore deploymentStore,
        IRecoveryAssessmentStore assessmentStore,
        IRecoveryPlanStore recoveryPlanStore,
        IRecoveryExecutionStore executionStore,
        IRecoveryApprovalStore approvalStore,
        ILogger<EnvironmentRecoveryService> logger,
        RecoveryAssessmentEngine? assessmentEngine = null,
        RecoveryPlanEngine? planEngine = null,
        RecoveryVerificationEngine? verificationEngine = null,
        ExecutionPolicy? policy = null)
    {
        _deployments = Ensure.NotNull(deployments, nameof(deployments));
        _plans = Ensure.NotNull(plans, nameof(plans));
        _planStore = Ensure.NotNull(planStore, nameof(planStore));
        _snapshots = Ensure.NotNull(snapshots, nameof(snapshots));
        _capture = Ensure.NotNull(capture, nameof(capture));
        _registry = Ensure.NotNull(registry, nameof(registry));
        _dependencies = Ensure.NotNull(dependencies, nameof(dependencies));
        _verifications = Ensure.NotNull(verifications, nameof(verifications));
        _integrity = Ensure.NotNull(integrity, nameof(integrity));
        _mutations = Ensure.NotNull(mutations, nameof(mutations));
        _applier = Ensure.NotNull(applier, nameof(applier));
        _deploymentStore = Ensure.NotNull(deploymentStore, nameof(deploymentStore));
        _assessmentStore = Ensure.NotNull(assessmentStore, nameof(assessmentStore));
        _recoveryPlanStore = Ensure.NotNull(recoveryPlanStore, nameof(recoveryPlanStore));
        _executionStore = Ensure.NotNull(executionStore, nameof(executionStore));
        _approvalStore = Ensure.NotNull(approvalStore, nameof(approvalStore));
        _logger = Ensure.NotNull(logger, nameof(logger));
        _assessmentEngine = assessmentEngine ?? new RecoveryAssessmentEngine();
        _planEngine = planEngine ?? new RecoveryPlanEngine();
        _verificationEngine = verificationEngine ?? new RecoveryVerificationEngine();
        _policy = policy ?? ExecutionPolicy.Default;
    }

    public async Task<RecoveryAssessment> AssessAsync(
        Guid deploymentId,
        string actor,
        RecoveryMode mode = RecoveryMode.FullManagedState,
        IReadOnlyList<string>? selectedKeys = null,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        DateTimeOffset started = DateTimeOffset.UtcNow;

        Deployment deployment = await _deployments.GetAsync(deploymentId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Deployment '{deploymentId:D}' was not found.");

        PromotionPlan originalPlan = await LoadOriginalPlanAsync(deployment.PlanId, cancellationToken).ConfigureAwait(false);

        EnvironmentSnapshot? baseline = await _snapshots
            .GetBySnapshotIdAsync(deployment.TargetSnapshotId, cancellationToken)
            .ConfigureAwait(false);
        if (baseline is null || baseline.Status != SnapshotCaptureStatus.Completed)
        {
            RecoveryAssessment failed = BuildBaselineMissingAssessment(
                deployment, originalPlan, actor, started, mode, baseline);
            return await _assessmentStore.SaveAsync(failed, cancellationToken).ConfigureAwait(false);
        }

        if (!SnapshotSchemaVersion.IsCompatible(baseline.SchemaVersion))
        {
            throw new InvalidOperationException(
                "This was deployed with an earlier version of Environment Manager, whose restore points cannot be used any more.");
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
                .CaptureAsync(deployment.TargetEnvironmentId, baseline.Scope, actor.Trim(), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ENV-11 observed snapshot capture failed for deployment {DeploymentId}", deploymentId);
            RecoveryAssessment failedCapture = BuildFailedAssessment(
                deployment,
                originalPlan,
                actor,
                started,
                mode,
                baseline,
                null,
                RecoveryFindingCode.SnapshotIntegrityFailure,
                "SnapshotCaptureFailed");
            return await _assessmentStore.SaveAsync(failedCapture, cancellationToken).ConfigureAwait(false);
        }

        if (observed.Status != SnapshotCaptureStatus.Completed)
        {
            // CaptureAsync may fail the snapshot when registry ExpectedRemoteIdentity drifts
            // (IdentityMismatch). Surface that as a failed assessment instead of throwing in AnalyzeSnapshot.
            bool identityMismatch = string.Equals(observed.ErrorCode, "IdentityMismatch", StringComparison.Ordinal)
                || (!string.IsNullOrWhiteSpace(deployment.TargetRemoteIdentity)
                    && !string.IsNullOrWhiteSpace(currentIdentity)
                    && !string.Equals(deployment.TargetRemoteIdentity, currentIdentity, StringComparison.Ordinal));
            string findingCode = identityMismatch
                ? RecoveryFindingCode.IdentityMismatch
                : RecoveryFindingCode.SnapshotIntegrityFailure;
            string message = identityMismatch
                ? $"IdentityMismatch: planned '{deployment.TargetRemoteIdentity}', current '{currentIdentity}'."
                : (observed.ErrorMessage ?? observed.ErrorCode ?? "Observed snapshot is not Completed.");
            RecoveryAssessment failedObserved = BuildFailedAssessment(
                deployment,
                originalPlan,
                actor,
                started,
                mode,
                baseline,
                observed,
                findingCode,
                message);
            return await _assessmentStore.SaveAsync(failedObserved, cancellationToken).ConfigureAwait(false);
        }

        if (target is not null)
        {
            SnapshotIntegrityValidator.ValidationResult integrity = _integrity.Validate(
                observed,
                target,
                expectedRemoteIdentity: deployment.TargetRemoteIdentity);
            if (!integrity.IsValid)
            {
                string findingCode = string.Equals(integrity.ErrorCode, "IdentityMismatch", StringComparison.Ordinal)
                    ? RecoveryFindingCode.IdentityMismatch
                    : RecoveryFindingCode.SnapshotIntegrityFailure;
                RecoveryAssessment failedIntegrity = BuildFailedAssessment(
                    deployment,
                    originalPlan,
                    actor,
                    started,
                    mode,
                    baseline,
                    observed,
                    findingCode,
                    integrity.ErrorCode ?? "SnapshotIntegrityFailed");
                return await _assessmentStore.SaveAsync(failedIntegrity, cancellationToken).ConfigureAwait(false);
            }
        }

        EnvironmentSnapshot? sourceSnapshot = await _snapshots
            .GetBySnapshotIdAsync(deployment.SourceSnapshotId, cancellationToken)
            .ConfigureAwait(false);

        DependencyAnalysis observedDeps = _dependencies.AnalyzeSnapshot(observed);

        IReadOnlyList<DeploymentVerification> existingVerifications = await _verifications
            .ListForDeploymentAsync(deploymentId, skip: 0, take: 1, cancellationToken)
            .ConfigureAwait(false);
        DeploymentVerification? latestVerification = existingVerifications.FirstOrDefault();

        HashSet<string>? selected = selectedKeys is { Count: > 0 }
            ? new HashSet<string>(selectedKeys, StringComparer.Ordinal)
            : null;

        RecoveryAssessment result = _assessmentEngine.Assess(
            deployment,
            originalPlan,
            baseline,
            observed,
            sourceSnapshot,
            observedDeps,
            latestVerification,
            currentIdentity,
            actor.Trim(),
            mode,
            selected,
            startedUtc: started);

        _logger.LogInformation(
            "ENV-11 assessment {AssessmentId} deployment={DeploymentId} status={Status} recommended={Recommended}",
            result.Id,
            deployment.Id,
            result.Status,
            result.Summary.RecommendedStepCount);

        return await _assessmentStore.SaveAsync(result, cancellationToken).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<RecoveryAssessment>> ListAssessmentsAsync(
        Guid deploymentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        _assessmentStore.ListForDeploymentAsync(deploymentId, skip, take, cancellationToken);

    public Task<RecoveryAssessment?> GetAssessmentAsync(Guid assessmentId, CancellationToken cancellationToken = default) =>
        _assessmentStore.GetByIdAsync(assessmentId, cancellationToken);

    public async Task<RecoveryPlan> CreatePlanAsync(
        Guid assessmentId,
        string actor,
        RecoveryMode mode = RecoveryMode.FullManagedState,
        IReadOnlyList<string>? selectedKeys = null,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        RecoveryAssessment assessment = await _assessmentStore.GetByIdAsync(assessmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Recovery assessment '{assessmentId:D}' was not found.");

        if (assessment.Status is not (RecoveryAssessmentStatus.Eligible or RecoveryAssessmentStatus.EligibleWithWarnings))
        {
            throw new InvalidOperationException(
                $"Assessment '{assessmentId:D}' is not eligible for planning (status={assessment.Status}).");
        }

        Deployment deployment = await _deployments.GetAsync(assessment.DeploymentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Deployment '{assessment.DeploymentId:D}' was not found.");

        PromotionPlan originalPlan = await LoadOriginalPlanAsync(deployment.PlanId, cancellationToken).ConfigureAwait(false);

        EnvironmentSnapshot baseline = await _snapshots
            .GetBySnapshotIdAsync(assessment.BaselineSnapshotId ?? deployment.TargetSnapshotId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Recovery baseline snapshot is missing.");
        EnvironmentSnapshot observed = await _snapshots
            .GetBySnapshotIdAsync(assessment.ObservedSnapshotId ?? Guid.Empty, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Observed snapshot for assessment is missing.");

        DependencyAnalysis observedDeps = _dependencies.AnalyzeSnapshot(observed);
        HashSet<string>? selected = selectedKeys is { Count: > 0 }
            ? new HashSet<string>(selectedKeys, StringComparer.Ordinal)
            : null;

        RecoveryPlan plan = _planEngine.CreatePlan(
            assessment,
            deployment,
            originalPlan,
            baseline,
            observed,
            observedDeps,
            actor.Trim(),
            mode,
            selected,
            baselineDependencies: _dependencies.AnalyzeSnapshot(baseline));

        return await _recoveryPlanStore.SaveAsync(plan, cancellationToken).ConfigureAwait(false);
    }

    public Task<RecoveryPlan?> GetPlanAsync(Guid planId, CancellationToken cancellationToken = default) =>
        _recoveryPlanStore.GetByIdAsync(planId, cancellationToken);

    public async Task<RecoveryApproval> RequestApprovalAsync(
        Guid recoveryPlanId,
        string actor,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        RecoveryPlan plan = await _recoveryPlanStore.GetByIdAsync(recoveryPlanId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Recovery plan '{recoveryPlanId:D}' was not found.");

        if (plan.Status is RecoveryPlanStatus.Blocked or RecoveryPlanStatus.Failed or RecoveryPlanStatus.Stale)
        {
            throw new InvalidOperationException($"Recovery plan '{recoveryPlanId:D}' cannot be approved (status={plan.Status}).");
        }

        RecoveryApproval? latest = await _approvalStore.GetLatestForPlanAsync(recoveryPlanId, cancellationToken)
            .ConfigureAwait(false);
        if (latest is { Status: RecoveryApprovalStatus.Pending }
            && string.Equals(latest.RecoveryPlanFingerprint, plan.Fingerprint, StringComparison.Ordinal))
        {
            return latest;
        }

        if (latest is { Status: RecoveryApprovalStatus.Pending }
            && !string.Equals(latest.RecoveryPlanFingerprint, plan.Fingerprint, StringComparison.Ordinal))
        {
            RecoveryApproval invalidated = latest.With(
                status: RecoveryApprovalStatus.Invalidated,
                decidedBy: "system",
                decidedUtc: DateTimeOffset.UtcNow,
                comment: "PlanFingerprintChanged");
            await _approvalStore.SaveAsync(invalidated, cancellationToken).ConfigureAwait(false);
        }

        var approval = new RecoveryApproval(
            Guid.NewGuid(),
            plan.Id,
            plan.Fingerprint,
            RecoveryApprovalStatus.Pending,
            actor.Trim(),
            DateTimeOffset.UtcNow);

        return await _approvalStore.SaveAsync(approval, cancellationToken).ConfigureAwait(false);
    }

    public async Task<RecoveryApproval> ApproveAsync(
        Guid approvalId,
        string actor,
        string? comment,
        bool destructiveAck,
        bool criticalAck,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        RecoveryApproval approval = await _approvalStore.GetByIdAsync(approvalId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Recovery approval '{approvalId:D}' was not found.");

        if (approval.Status != RecoveryApprovalStatus.Pending)
        {
            throw new InvalidOperationException($"Recovery approval '{approvalId:D}' is not pending.");
        }

        RecoveryPlan plan = await _recoveryPlanStore.GetByIdAsync(approval.RecoveryPlanId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Recovery plan '{approval.RecoveryPlanId:D}' was not found.");

        if (!string.Equals(approval.RecoveryPlanFingerprint, plan.Fingerprint, StringComparison.Ordinal))
        {
            RecoveryApproval invalidated = approval.With(
                status: RecoveryApprovalStatus.Invalidated,
                decidedBy: actor.Trim(),
                decidedUtc: DateTimeOffset.UtcNow,
                comment: "PlanFingerprintMismatch");
            return await _approvalStore.SaveAsync(invalidated, cancellationToken).ConfigureAwait(false);
        }

        if (plan.Destructive && !destructiveAck)
        {
            throw new InvalidOperationException(nameof(RecoveryFailureCode.DestructiveAcknowledgementRequired));
        }

        if (plan.RiskLevel == ImpactRiskLevel.Critical && !criticalAck)
        {
            throw new InvalidOperationException(nameof(RecoveryFailureCode.CriticalAcknowledgementRequired));
        }

        RecoveryApproval decided = approval.With(
            status: RecoveryApprovalStatus.Approved,
            decidedBy: actor.Trim(),
            decidedUtc: DateTimeOffset.UtcNow,
            comment: comment,
            destructiveAcknowledged: destructiveAck,
            criticalAcknowledged: criticalAck);
        return await _approvalStore.SaveAsync(decided, cancellationToken).ConfigureAwait(false);
    }

    public async Task<RecoveryApproval> RejectAsync(
        Guid approvalId,
        string actor,
        string? comment,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        RecoveryApproval approval = await _approvalStore.GetByIdAsync(approvalId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Recovery approval '{approvalId:D}' was not found.");

        if (approval.Status != RecoveryApprovalStatus.Pending)
        {
            throw new InvalidOperationException($"Recovery approval '{approvalId:D}' is not pending.");
        }

        RecoveryApproval decided = approval.With(
            status: RecoveryApprovalStatus.Rejected,
            decidedBy: actor.Trim(),
            decidedUtc: DateTimeOffset.UtcNow,
            comment: comment);
        return await _approvalStore.SaveAsync(decided, cancellationToken).ConfigureAwait(false);
    }

    public async Task<RecoveryExecution> ExecuteAsync(
        Guid recoveryPlanId,
        string actor,
        bool productionConfirmed = false,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        RecoveryPlan plan = await _recoveryPlanStore.GetByIdAsync(recoveryPlanId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Recovery plan '{recoveryPlanId:D}' was not found.");

        RecoveryExecution? existingRestored = await _executionStore
            .GetRestoredForPlanAsync(plan.Id, plan.Fingerprint, cancellationToken)
            .ConfigureAwait(false);
        if (existingRestored is not null)
        {
            return existingRestored;
        }

        RecoveryApproval? approval = await _approvalStore.GetLatestForPlanAsync(plan.Id, cancellationToken)
            .ConfigureAwait(false);
        if (approval is null
            || approval.Status != RecoveryApprovalStatus.Approved
            || !string.Equals(approval.RecoveryPlanFingerprint, plan.Fingerprint, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(nameof(RecoveryFailureCode.ApprovalInvalid));
        }

        ManagedEnvironment? target = await _registry.GetAsync(plan.TargetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        if (target is { Type: EnvironmentType.Production }
            && _policy.RequireProductionConfirmation
            && !productionConfirmed)
        {
            throw new InvalidOperationException(nameof(RecoveryFailureCode.ProductionConfirmationRequired));
        }

        string executionFingerprint = RecoveryExecutionFingerprint.Compute(
            plan.SchemaVersion,
            plan.PolicyVersion,
            plan.Fingerprint,
            plan.Steps.OrderBy(s => s.Sequence).Select(s => s.Fingerprint));

        Guid executionId = Guid.NewGuid();
        DateTimeOffset started = DateTimeOffset.UtcNow;
        var draftSteps = plan.Steps.Select(s => new RecoveryExecutionStep(
            Guid.NewGuid(),
            executionId,
            s.Id,
            s.Fingerprint,
            s.Sequence,
            s.Operation,
            s.Kind,
            s.Identity,
            s.DisplayName,
            RecoveryStepStatus.Pending)).ToArray();

        var events = new List<RecoveryAuditEvent>
        {
            new(Guid.NewGuid(), "ExecutionStarted", actor.Trim(), started, executionId, plan.Id),
        };

        var draft = new RecoveryExecution(
            executionId,
            plan.Id,
            plan.Fingerprint,
            plan.DeploymentId,
            plan.AssessmentId,
            plan.TargetEnvironmentId,
            plan.TargetRemoteIdentity,
            RecoveryExecutionStatus.Validating,
            actor.Trim(),
            started,
            completedUtc: null,
            plan.SchemaVersion,
            plan.PolicyVersion,
            executionFingerprint,
            draftSteps,
            events);

        draft = await _executionStore.SaveAsync(draft, cancellationToken).ConfigureAwait(false);

        DeploymentLock? existingLock = await _deploymentStore.GetLockAsync(plan.TargetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (existingLock is not null && existingLock.IsExpired(now))
        {
            await _deploymentStore
                .MarkStaleLockRecoveryAsync(existingLock.TargetEnvironmentId, existingLock.DeploymentId, cancellationToken)
                .ConfigureAwait(false);
            existingLock = null;
        }

        var lockModel = new DeploymentLock(
            plan.TargetEnvironmentId,
            draft.Id,
            actor.Trim(),
            now,
            now.Add(_policy.LockLease),
            plan.TargetRemoteIdentity);
        DeploymentLock? acquired = await _deploymentStore.TryAcquireLockAsync(lockModel, cancellationToken)
            .ConfigureAwait(false);
        if (acquired is null)
        {
            RecoveryExecution lockedFail = draft.With(
                status: RecoveryExecutionStatus.Failed,
                completedUtc: DateTimeOffset.UtcNow,
                events: draft.Events.Concat(
                [
                    new RecoveryAuditEvent(
                        Guid.NewGuid(),
                        "ExecutionFailed",
                        actor.Trim(),
                        DateTimeOffset.UtcNow,
                        draft.Id,
                        plan.Id,
                        "TargetLocked",
                        RecoveryFailureCode.TargetLocked),
                ]).ToArray(),
                failureCode: RecoveryFailureCode.TargetLocked,
                failureMessage: "TargetLocked");
            RecoveryExecution? saved = await _executionStore
                .TryUpdateAsync(lockedFail, draft.ConcurrencyToken, cancellationToken)
                .ConfigureAwait(false);
            return saved ?? lockedFail;
        }

        events = draft.Events.Concat(
        [
            new RecoveryAuditEvent(Guid.NewGuid(), "LockAcquired", actor.Trim(), DateTimeOffset.UtcNow, draft.Id, plan.Id),
        ]).ToList();

        RecoveryExecution running = draft.With(status: RecoveryExecutionStatus.Running, events: events);
        running = await _executionStore.TryUpdateAsync(running, draft.ConcurrencyToken, cancellationToken)
            .ConfigureAwait(false) ?? running;

        // Freshness: observed at plan time should still match current capture fingerprint when possible.
        EnvironmentSnapshot? planObserved = plan.ObservedSnapshotId is Guid obsId
            ? await _snapshots.GetBySnapshotIdAsync(obsId, cancellationToken).ConfigureAwait(false)
            : null;
        EnvironmentSnapshot? currentObserved = null;
        try
        {
            currentObserved = await _capture
                .CaptureAsync(plan.TargetEnvironmentId, planObserved?.Scope, actor.Trim(), cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ENV-11 pre-execution capture failed for plan {PlanId}", plan.Id);
        }

        if ((target is null || !_applier.IsThisSite(target)) && currentObserved is not { Status: SnapshotCaptureStatus.Completed })
        {
            return await FailAndReleaseAsync(
                running,
                plan,
                actor,
                RecoveryFailureCode.StepPreconditionFailed,
                "The target could not be read. Nothing was changed.",
                acquired.FencingToken,
                cancellationToken).ConfigureAwait(false);
        }

        if (planObserved is not null
            && currentObserved is { Status: SnapshotCaptureStatus.Completed }
            && !string.IsNullOrWhiteSpace(planObserved.StateFingerprint)
            && !string.Equals(
                planObserved.StateFingerprint,
                currentObserved.StateFingerprint,
                StringComparison.OrdinalIgnoreCase))
        {
            // Per-step precondition revalidation still runs; whole-state drift is PlanStale only when
            // restore steps rely on ObservedFingerprintAtPlan that no longer matches.
            bool stale = plan.Steps.Any(s =>
                s.Operation is RecoveryOperation.RestoreModified or RecoveryOperation.RemoveCreated
                && !string.IsNullOrWhiteSpace(s.ObservedFingerprintAtPlan)
                && currentObserved.Items.Any(i =>
                    string.Equals(i.StableKey, s.StableKey, StringComparison.Ordinal)
                    && !string.Equals(i.Fingerprint, s.ObservedFingerprintAtPlan, StringComparison.OrdinalIgnoreCase)));
            if (stale)
            {
                RecoveryExecution staleFail = await FailAndReleaseAsync(
                    running,
                    plan,
                    actor,
                    RecoveryFailureCode.PlanStale,
                    "PlanStale: observed state drifted since plan creation.",
                    acquired.FencingToken,
                    cancellationToken).ConfigureAwait(false);
                return staleFail;
            }
        }

        var stepStates = running.Steps.ToList();
        var removed = new List<SnapshotItem>();
        var childrenLater = new List<TargetStepApplier.Step>();
        IReadOnlyList<SnapshotItem>? baselineItems = (await _snapshots
            .GetBySnapshotIdAsync(plan.BaselineSnapshotId ?? Guid.Empty, cancellationToken)
            .ConfigureAwait(false))?.Items;
        bool anyMutationSucceeded = false;
        RecoveryFailureCode terminalFailure = RecoveryFailureCode.None;
        string? terminalMessage = null;

        try
        {
            foreach (RecoveryPlanStep planStep in plan.Steps.OrderBy(s => s.Sequence))
            {
                cancellationToken.ThrowIfCancellationRequested();

                bool fenceValid = await _deploymentStore
                    .ValidateFenceAsync(plan.TargetEnvironmentId, draft.Id, acquired.FencingToken, cancellationToken)
                    .ConfigureAwait(false);
                if (!fenceValid)
                {
                    terminalFailure = RecoveryFailureCode.TargetLocked;
                    terminalMessage = "FencedOut: coordinator no longer owns the execution lock.";
                    MarkRemainingSkipped(stepStates, 0);
                    break;
                }

                _ = await _deploymentStore.TryRenewLockAsync(
                        plan.TargetEnvironmentId,
                        draft.Id,
                        acquired.FencingToken,
                        DateTimeOffset.UtcNow.Add(_policy.LockLease),
                        cancellationToken)
                    .ConfigureAwait(false);

                RecoveryExecutionStep depStep = stepStates.First(s => s.PlanStepId == planStep.Id);
                DateTimeOffset stepStart = DateTimeOffset.UtcNow;
                depStep = depStep.With(status: RecoveryStepStatus.Validating, startedUtc: stepStart);
                ReplaceStep(stepStates, depStep);
                running = await PersistStepsAsync(running, stepStates, cancellationToken).ConfigureAwait(false);

                if (planStep.Operation == RecoveryOperation.NoOp)
                {
                    depStep = depStep.With(
                        status: RecoveryStepStatus.Skipped,
                        completedUtc: DateTimeOffset.UtcNow,
                        result: new StepResult(
                            true,
                            PlanOperation.NoOp,
                            planStep.Kind,
                            depStep.Identity,
                            null,
                            null,
                            null,
                            "NoOp"));
                    ReplaceStep(stepStates, depStep);
                    continue;
                }

                if (planStep.Operation == RecoveryOperation.Blocked)
                {
                    terminalFailure = RecoveryFailureCode.PlanBlocked;
                    terminalMessage = planStep.BlockedReason ?? "Blocked";
                    depStep = depStep.With(
                        status: RecoveryStepStatus.Blocked,
                        completedUtc: DateTimeOffset.UtcNow,
                        failureMessage: terminalMessage);
                    ReplaceStep(stepStates, depStep);
                    MarkRemainingSkipped(stepStates, depStep.Sequence + 1);
                    break;
                }

                PlanOperation? mapped = RecoveryRestoreSupport.MapToPlanOperation(planStep.Operation);
                if (mapped is null || !RecoveryRestoreSupport.CanRestore(planStep.Kind, planStep.Operation))
                {
                    terminalFailure = RecoveryFailureCode.CapabilityUnsupported;
                    terminalMessage = RecoveryRestoreSupport.UnsupportedReason(planStep.Kind, planStep.Operation);
                    depStep = depStep.With(
                        status: RecoveryStepStatus.Failed,
                        completedUtc: DateTimeOffset.UtcNow,
                        failureMessage: terminalMessage);
                    ReplaceStep(stepStates, depStep);
                    MarkRemainingSkipped(stepStates, depStep.Sequence + 1);
                    break;
                }

                MutationInspectResult inspect = target is not null && _applier.IsThisSite(target)
                    ? await _mutations
                        .InspectAsync(planStep.Kind, planStep.Identity, logicalAlias: null, cancellationToken)
                        .ConfigureAwait(false)
                    : InspectIn(currentObserved!, planStep, removed);

                // What earlier steps removed can be mentioned by this item.
                SnapshotItem? observedItem = currentObserved?.Items.FirstOrDefault(i =>
                    string.Equals(i.StableKey, planStep.StableKey, StringComparison.Ordinal));
                string? observedNow = observedItem is not null && observedItem.Fingerprint == planStep.ObservedFingerprintAtPlan
                    ? SchemaLinks.FingerprintWithout(observedItem, removed)
                    : planStep.ObservedFingerprintAtPlan;

                // Preconditions: Create expects absent; Update/Delete expect present + fingerprint.
                if (mapped == PlanOperation.Create && inspect.Exists)
                {
                    terminalFailure = RecoveryFailureCode.StepPreconditionFailed;
                    terminalMessage = "CreatePreconditionFailed: target item already exists.";
                    depStep = depStep.With(
                        status: RecoveryStepStatus.Failed,
                        completedUtc: DateTimeOffset.UtcNow,
                        failureMessage: terminalMessage);
                    ReplaceStep(stepStates, depStep);
                    MarkRemainingSkipped(stepStates, depStep.Sequence + 1);
                    break;
                }

                if (mapped is PlanOperation.Update or PlanOperation.Delete)
                {
                    string? expectedFp = observedNow
                        ?? planStep.ExpectedFingerprint
                        ?? planStep.BaselineFingerprint;
                    if (!inspect.Exists)
                    {
                        terminalFailure = RecoveryFailureCode.StepPreconditionFailed;
                        terminalMessage = $"{mapped}PreconditionFailed: target item missing.";
                        depStep = depStep.With(
                            status: RecoveryStepStatus.Failed,
                            completedUtc: DateTimeOffset.UtcNow,
                            failureMessage: terminalMessage);
                        ReplaceStep(stepStates, depStep);
                        MarkRemainingSkipped(stepStates, depStep.Sequence + 1);
                        break;
                    }

                    if (!string.IsNullOrWhiteSpace(expectedFp)
                        && !string.IsNullOrWhiteSpace(inspect.Fingerprint)
                        && !string.Equals(expectedFp, inspect.Fingerprint, StringComparison.OrdinalIgnoreCase)
                        && mapped == PlanOperation.Delete)
                    {
                        // For RemoveCreated, expected is the observed-at-plan fingerprint.
                        terminalFailure = RecoveryFailureCode.StepPreconditionFailed;
                        terminalMessage = "DeletePreconditionFailed: fingerprint mismatch.";
                        depStep = depStep.With(
                            status: RecoveryStepStatus.Failed,
                            completedUtc: DateTimeOffset.UtcNow,
                            failureMessage: terminalMessage);
                        ReplaceStep(stepStates, depStep);
                        MarkRemainingSkipped(stepStates, depStep.Sequence + 1);
                        break;
                    }

                    if (mapped == PlanOperation.Update
                        && !string.IsNullOrWhiteSpace(observedNow)
                        && !string.IsNullOrWhiteSpace(inspect.Fingerprint)
                        && !string.Equals(
                            observedNow,
                            inspect.Fingerprint,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        terminalFailure = RecoveryFailureCode.PlanStale;
                        terminalMessage = "PlanStale: observed fingerprint changed before RestoreModified.";
                        depStep = depStep.With(
                            status: RecoveryStepStatus.Failed,
                            completedUtc: DateTimeOffset.UtcNow,
                            failureMessage: terminalMessage);
                        ReplaceStep(stepStates, depStep);
                        MarkRemainingSkipped(stepStates, depStep.Sequence + 1);
                        break;
                    }
                }

                depStep = depStep.With(status: RecoveryStepStatus.Running);
                ReplaceStep(stepStates, depStep);
                running = await PersistStepsAsync(running, stepStates, cancellationToken).ConfigureAwait(false);

                string? canonical = planStep.CanonicalData ?? string.Empty;
                string? expectedForMutation = observedNow
                    ?? inspect.Fingerprint
                    ?? planStep.ExpectedFingerprint
                    ?? string.Empty;

                var sw = Stopwatch.StartNew();
                StepResult result = await _applier
                    .ApplyAsync(
                        target,
                        plan.TargetRemoteIdentity,
                        new TargetStepApplier.Step(
                            running.Id,
                            planStep.Fingerprint,
                            mapped.Value,
                            planStep.Kind,
                            planStep.Identity,
                            LogicalAlias: null,
                            expectedForMutation,
                            canonical),
                        cancellationToken)
                    .ConfigureAwait(false);
                sw.Stop();

                _logger.LogInformation(
                    "ENV-11 step {Sequence} {Operation}->{Mapped} {Kind} execution={ExecutionId} plan={PlanId} status={Success} durationMs={DurationMs}",
                    depStep.Sequence,
                    planStep.Operation,
                    mapped,
                    planStep.Kind,
                    running.Id,
                    plan.Id,
                    result.Success,
                    sw.ElapsedMilliseconds);

                if (result.Success)
                {
                    anyMutationSucceeded = true;
                    if (mapped == PlanOperation.Delete && observedItem is not null)
                    {
                        removed.Add(observedItem);
                    }
                    else if (planStep.Kind == SnapshotItemKind.DocumentType
                        && result.ObservedFingerprint is string left
                        && SchemaLinks.AllowsBelow(canonical, plan.Steps
                            .Where(s => s.Sequence > planStep.Sequence && s.Operation == RecoveryOperation.RestoreDeleted)
                            .Select(s => baselineItems?.FirstOrDefault(i => i.StableKey == s.StableKey)?.LogicalAlias)))
                    {
                        childrenLater.Add(new TargetStepApplier.Step(
                            running.Id,
                            SnapshotFingerprint.Sha256Hex(planStep.Fingerprint + ":children"),
                            PlanOperation.Update,
                            planStep.Kind,
                            planStep.Identity,
                            LogicalAlias: null,
                            left,
                            canonical));
                    }

                    depStep = depStep.With(
                        status: RecoveryStepStatus.Succeeded,
                        completedUtc: DateTimeOffset.UtcNow,
                        result: result);
                    ReplaceStep(stepStates, depStep);
                    events = running.Events.Concat(
                    [
                        new RecoveryAuditEvent(
                            Guid.NewGuid(),
                            "StepSucceeded",
                            actor.Trim(),
                            DateTimeOffset.UtcNow,
                            running.Id,
                            plan.Id,
                            $"seq={depStep.Sequence}"),
                    ]).ToList();
                    running = running.With(events: events);
                    running = await PersistStepsAsync(running, stepStates, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    terminalFailure = RecoveryFailureCode.MutationFailed;
                    terminalMessage = result.Message;
                    depStep = depStep.With(
                        status: RecoveryStepStatus.Failed,
                        completedUtc: DateTimeOffset.UtcNow,
                        result: result,
                        failureMessage: terminalMessage);
                    ReplaceStep(stepStates, depStep);
                    events = running.Events.Concat(
                    [
                        new RecoveryAuditEvent(
                            Guid.NewGuid(),
                            "StepFailed",
                            actor.Trim(),
                            DateTimeOffset.UtcNow,
                            running.Id,
                            plan.Id,
                            terminalMessage,
                            terminalFailure),
                    ]).ToList();
                    running = running.With(events: events);
                    MarkRemainingSkipped(stepStates, depStep.Sequence + 1);
                    running = await PersistStepsAsync(running, stepStates, cancellationToken).ConfigureAwait(false);
                    break;
                }
            }

            foreach (TargetStepApplier.Step step in terminalFailure == RecoveryFailureCode.None ? childrenLater : [])
            {
                StepResult result = await _applier
                    .ApplyAsync(target, plan.TargetRemoteIdentity, step, cancellationToken)
                    .ConfigureAwait(false);
                if (!result.Success)
                {
                    terminalFailure = RecoveryFailureCode.MutationFailed;
                    terminalMessage = $"The types allowed below a restored type could not be set. {result.Message}";
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ENV-11 unexpected failure execution={ExecutionId}", running.Id);
            terminalFailure = RecoveryFailureCode.UnexpectedFailure;
            terminalMessage = "UnexpectedFailure";
        }

        // Post-recovery snapshot + verification
        EnvironmentSnapshot? postSnapshot = null;
        RecoveryVerification? verification = null;
        try
        {
            postSnapshot = await _capture
                .CaptureAsync(plan.TargetEnvironmentId, planObserved?.Scope, actor.Trim(), cancellationToken)
                .ConfigureAwait(false);
            if (postSnapshot.Status == SnapshotCaptureStatus.Completed)
            {
                RecoveryExecution forVerify = running.With(steps: stepStates);
                verification = _verificationEngine.Verify(forVerify, plan, postSnapshot);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ENV-11 post-recovery verification capture failed execution={ExecutionId}", running.Id);
        }

        RecoveryExecutionStatus finalStatus = terminalFailure switch
        {
            RecoveryFailureCode.None when verification?.Status is VerificationStatus.Verified
                or VerificationStatus.VerifiedWithWarnings or null => RecoveryExecutionStatus.Restored,
            RecoveryFailureCode.None => RecoveryExecutionStatus.PartiallyRestored,
            _ when anyMutationSucceeded => RecoveryExecutionStatus.PartiallyRestored,
            _ => RecoveryExecutionStatus.Failed,
        };

        if (terminalFailure == RecoveryFailureCode.None
            && verification?.Status is VerificationStatus.Mismatch or VerificationStatus.Failed)
        {
            finalStatus = RecoveryExecutionStatus.PartiallyRestored;
            terminalFailure = RecoveryFailureCode.MutationFailed;
            terminalMessage = "PostRecoveryVerificationMismatch";
        }

        events = running.Events.Concat(
        [
            new RecoveryAuditEvent(
                Guid.NewGuid(),
                finalStatus == RecoveryExecutionStatus.Restored ? "ExecutionSucceeded" : "ExecutionCompleted",
                actor.Trim(),
                DateTimeOffset.UtcNow,
                running.Id,
                plan.Id,
                terminalMessage,
                terminalFailure),
            new RecoveryAuditEvent(
                Guid.NewGuid(),
                "LockReleased",
                actor.Trim(),
                DateTimeOffset.UtcNow,
                running.Id,
                plan.Id),
        ]).ToList();

        RecoveryExecution finished = running.With(
            status: finalStatus,
            completedUtc: DateTimeOffset.UtcNow,
            steps: stepStates,
            events: events,
            failureCode: terminalFailure,
            failureMessage: terminalMessage,
            observedPostSnapshotId: postSnapshot?.SnapshotId,
            verificationId: verification?.Id,
            verification: verification);

        RecoveryExecution? savedFinal = await _executionStore
            .TryUpdateAsync(finished, running.ConcurrencyToken, cancellationToken)
            .ConfigureAwait(false);
        await _deploymentStore.ReleaseLockAsync(
                plan.TargetEnvironmentId, running.Id, acquired?.FencingToken, cancellationToken)
            .ConfigureAwait(false);
        return savedFinal ?? finished;
    }

    public Task<RecoveryExecution?> GetExecutionAsync(Guid executionId, CancellationToken cancellationToken = default) =>
        _executionStore.GetByIdAsync(executionId, cancellationToken);

    public Task<IReadOnlyList<RecoveryExecution>> ListExecutionsAsync(
        Guid? deploymentId = null,
        Guid? recoveryPlanId = null,
        Guid? targetEnvironmentId = null,
        RecoveryExecutionStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        _executionStore.ListAsync(deploymentId, recoveryPlanId, targetEnvironmentId, status, skip, take, cancellationToken);

    public async Task<RecoveryVerification?> GetExecutionVerificationAsync(
        Guid executionId,
        CancellationToken cancellationToken = default)
    {
        RecoveryExecution? execution = await _executionStore.GetByIdAsync(executionId, cancellationToken)
            .ConfigureAwait(false);
        return execution?.Verification;
    }

    private async Task<PromotionPlan> LoadOriginalPlanAsync(Guid planId, CancellationToken cancellationToken)
    {
        PromotionPlan? plan = await _plans.GetAsync(planId, cancellationToken).ConfigureAwait(false)
            ?? await _planStore.GetByIdAsync(planId, cancellationToken).ConfigureAwait(false);
        return plan ?? throw new InvalidOperationException($"Promotion plan '{planId:D}' was not found.");
    }

    private async Task<RecoveryExecution> FailAndReleaseAsync(
        RecoveryExecution running,
        RecoveryPlan plan,
        string actor,
        RecoveryFailureCode code,
        string message,
        long? fencingToken,
        CancellationToken cancellationToken)
    {
        RecoveryExecution failed = running.With(
            status: RecoveryExecutionStatus.Failed,
            completedUtc: DateTimeOffset.UtcNow,
            events: running.Events.Concat(
            [
                new RecoveryAuditEvent(
                    Guid.NewGuid(),
                    "ExecutionFailed",
                    actor.Trim(),
                    DateTimeOffset.UtcNow,
                    running.Id,
                    plan.Id,
                    message,
                    code),
                new RecoveryAuditEvent(
                    Guid.NewGuid(),
                    "LockReleased",
                    actor.Trim(),
                    DateTimeOffset.UtcNow,
                    running.Id,
                    plan.Id),
            ]).ToArray(),
            failureCode: code,
            failureMessage: message);
        RecoveryExecution? saved = await _executionStore
            .TryUpdateAsync(failed, running.ConcurrencyToken, cancellationToken)
            .ConfigureAwait(false);
        await _deploymentStore.ReleaseLockAsync(
                plan.TargetEnvironmentId, running.Id, fencingToken, cancellationToken)
            .ConfigureAwait(false);
        return saved ?? failed;
    }

    private async Task<RecoveryExecution> PersistStepsAsync(
        RecoveryExecution running,
        List<RecoveryExecutionStep> steps,
        CancellationToken cancellationToken)
    {
        RecoveryExecution updated = running.With(steps: steps);
        RecoveryExecution? saved = await _executionStore
            .TryUpdateAsync(updated, running.ConcurrencyToken, cancellationToken)
            .ConfigureAwait(false);
        return saved ?? updated;
    }

    private static void ReplaceStep(List<RecoveryExecutionStep> steps, RecoveryExecutionStep step)
    {
        int idx = steps.FindIndex(s => s.Id == step.Id);
        if (idx >= 0)
        {
            steps[idx] = step;
        }
    }

    private static void MarkRemainingSkipped(List<RecoveryExecutionStep> steps, int fromSequenceInclusive)
    {
        for (int i = 0; i < steps.Count; i++)
        {
            if (steps[i].Sequence >= fromSequenceInclusive
                && steps[i].Status is RecoveryStepStatus.Pending or RecoveryStepStatus.Validating)
            {
                steps[i] = steps[i].With(status: RecoveryStepStatus.Skipped, completedUtc: DateTimeOffset.UtcNow);
            }
        }
    }

    private static RecoveryAssessment BuildBaselineMissingAssessment(
        Deployment deployment,
        PromotionPlan plan,
        string actor,
        DateTimeOffset started,
        RecoveryMode mode,
        EnvironmentSnapshot? baseline) =>
        BuildFailedAssessment(
            deployment,
            plan,
            actor,
            started,
            mode,
            baseline,
            null,
            RecoveryFindingCode.RecoveryBaselineMissing,
            "Recovery baseline snapshot is missing or incomplete.");

    private static RecoveryAssessment BuildFailedAssessment(
        Deployment deployment,
        PromotionPlan plan,
        string actor,
        DateTimeOffset started,
        RecoveryMode mode,
        EnvironmentSnapshot? baseline,
        EnvironmentSnapshot? observed,
        string code,
        string message)
    {
        DateTimeOffset completed = DateTimeOffset.UtcNow;
        var findings = new[]
        {
            new RecoveryFinding(
                code,
                RecoveryFindingSeverity.Critical,
                null,
                deployment.TargetRemoteIdentity,
                null,
                null,
                null,
                message),
        };
        var summary = new RecoveryAssessmentSummary(0, 0, 0, 0, 1, 0, 0);
        string fp = RecoveryAssessmentFingerprint.Compute(
            RecoverySchemaVersion.CurrentLabel,
            RecoveryPolicyVersion.CurrentLabel,
            deployment.DeploymentFingerprint,
            plan.PlanFingerprint,
            baseline?.StateFingerprint,
            observed?.StateFingerprint,
            RecoveryAssessmentStatus.Failed,
            mode,
            summary,
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            findings,
            Array.Empty<RecoveryRecommendedOperation>());

        return new RecoveryAssessment(
            Guid.NewGuid(),
            deployment.Id,
            deployment.DeploymentFingerprint,
            plan.Id,
            plan.PlanFingerprint,
            deployment.SourceEnvironmentId,
            deployment.TargetEnvironmentId,
            deployment.TargetRemoteIdentity,
            baseline?.SnapshotId,
            baseline?.StateFingerprint,
            observed?.SnapshotId,
            observed?.StateFingerprint,
            RecoverySchemaVersion.CurrentLabel,
            RecoveryPolicyVersion.CurrentLabel,
            RecoveryAssessmentStatus.Failed,
            mode,
            actor.Trim(),
            started,
            completed,
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            Array.Empty<RecoveryChange>(),
            findings,
            Array.Empty<RecoveryRecommendedOperation>(),
            summary,
            fp,
            message);
    }

    /// <summary>What another site had when it was captured at the start of this run.</summary>
    private static MutationInspectResult InspectIn(
        EnvironmentSnapshot snapshot,
        RecoveryPlanStep step,
        IReadOnlyList<SnapshotItem> removed)
    {
        SnapshotItem? item = snapshot.Items.FirstOrDefault(i => string.Equals(i.StableKey, step.StableKey, StringComparison.Ordinal));
        return new MutationInspectResult(
            item is not null,
            item is null ? null : SchemaLinks.FingerprintWithout(item, removed),
            item?.CanonicalData, item?.StableKey);
    }
}
