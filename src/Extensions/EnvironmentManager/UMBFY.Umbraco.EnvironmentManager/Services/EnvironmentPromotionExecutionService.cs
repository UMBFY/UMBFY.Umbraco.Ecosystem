using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// ENV-09 controlled promotion execution. Loads persisted approved plans only —
/// never accepts client-supplied mutation steps. A local target is mutated in-process.
/// A remote target receives each supported step through the authenticated mutation/step contract.
/// Composition rows are projections of the owning content type and are not sent as standalone mutations.
/// </summary>
public sealed class EnvironmentPromotionExecutionService : IEnvironmentPromotionExecutionService
{
    private readonly IEnvironmentPromotionPlanService _plans;
    private readonly IEnvironmentApprovalService _approvals;
    private readonly IDeploymentStore _deployments;
    private readonly ISnapshotStore _snapshots;
    private readonly EnvironmentRegistryService _registry;
    private readonly LocalEnvironmentHealthService _localHealth;
    private readonly ISchemaMutationAdapter _mutations;
    private readonly IRemoteMutationStepClient _remoteSteps;
    private readonly IEnvironmentCredentialStore _credentials;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly ExecutionRevalidator _revalidator;
    private readonly DeploymentFactory _factory;
    private readonly ExecutionPolicy _policy;
    private readonly ILocalNodeIdentity? _localNode;
    private readonly ILogger<EnvironmentPromotionExecutionService> _logger;

    public EnvironmentPromotionExecutionService(
        IEnvironmentPromotionPlanService plans,
        IEnvironmentApprovalService approvals,
        IDeploymentStore deployments,
        ISnapshotStore snapshots,
        EnvironmentRegistryService registry,
        LocalEnvironmentHealthService localHealth,
        ISchemaMutationAdapter mutations,
        IRemoteMutationStepClient remoteSteps,
        IEnvironmentCredentialStore credentials,
        IOptionsMonitor<EnvironmentManagerOptions> options,
        ILogger<EnvironmentPromotionExecutionService> logger,
        ExecutionRevalidator? revalidator = null,
        DeploymentFactory? factory = null,
        ExecutionPolicy? policy = null,
        ILocalNodeIdentity? localNode = null)
    {
        _plans = Ensure.NotNull(plans, nameof(plans));
        _approvals = Ensure.NotNull(approvals, nameof(approvals));
        _deployments = Ensure.NotNull(deployments, nameof(deployments));
        _snapshots = Ensure.NotNull(snapshots, nameof(snapshots));
        _registry = Ensure.NotNull(registry, nameof(registry));
        _localHealth = Ensure.NotNull(localHealth, nameof(localHealth));
        _mutations = Ensure.NotNull(mutations, nameof(mutations));
        _remoteSteps = Ensure.NotNull(remoteSteps, nameof(remoteSteps));
        _credentials = Ensure.NotNull(credentials, nameof(credentials));
        _options = Ensure.NotNull(options, nameof(options));
        _logger = Ensure.NotNull(logger, nameof(logger));
        _policy = policy ?? ExecutionPolicy.Default;
        _revalidator = revalidator ?? new ExecutionRevalidator(_policy);
        _factory = factory ?? new DeploymentFactory(_policy);
        _localNode = localNode;
    }

    public async Task<Deployment> ExecuteAsync(
        Guid planId,
        string actor,
        bool productionConfirmed = false,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        PromotionPlan plan = await _plans.GetAsync(planId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Plan '{planId}' was not found.");

        Deployment? existingSuccess = await _deployments
            .GetSuccessfulForPlanAsync(plan.Id, plan.PlanFingerprint, plan.TargetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        if (existingSuccess is not null)
        {
            return existingSuccess;
        }

        Deployment? active = await _deployments
            .GetActiveForTargetAsync(plan.TargetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        if (active is not null && string.Equals(active.PlanFingerprint, plan.PlanFingerprint, StringComparison.Ordinal))
        {
            return active;
        }

        ApprovalRequest? approval = await _approvals.GetLatestForPlanAsync(planId, cancellationToken).ConfigureAwait(false);
        ExecutionEligibility eligibility = await _approvals
            .GetExecutionEligibilityAsync(planId, cancellationToken)
            .ConfigureAwait(false);
        plan = await _plans.GetAsync(planId, cancellationToken).ConfigureAwait(false) ?? plan;

        PlanFreshnessResult freshness = await _plans.ValidateFreshnessAsync(planId, cancellationToken).ConfigureAwait(false);
        plan = await _plans.GetAsync(planId, cancellationToken).ConfigureAwait(false) ?? plan;
        PreflightResult preflight = await _plans.RunPreflightAsync(planId, cancellationToken).ConfigureAwait(false);
        plan = await _plans.GetAsync(planId, cancellationToken).ConfigureAwait(false) ?? plan;

        ManagedEnvironment? target = await _registry.GetAsync(plan.TargetEnvironmentId, cancellationToken).ConfigureAwait(false);
        EnvironmentHealthReport health = _localHealth.GetHealth();
        bool targetHealthy = health.Overall is HealthState.Healthy or HealthState.Degraded;
        bool capabilitiesOk = plan.Steps.All(s =>
            s.Operation == PlanOperation.NoOp
            || IsOwnerAppliedComposition(s)
            || _mutations.Supports(s.Kind, s.Operation));

        DeploymentLock? existingLock = await _deployments.GetLockAsync(plan.TargetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (existingLock is not null && existingLock.IsExpired(now))
        {
            await _deployments
                .MarkStaleLockRecoveryAsync(existingLock.TargetEnvironmentId, existingLock.DeploymentId, cancellationToken)
                .ConfigureAwait(false);
            existingLock = null;
        }

        Deployment draft = _factory.Create(plan, approval?.Id, actor.Trim(), productionConfirmed);
        ExecutionValidationResult validation = _revalidator.Validate(
            plan,
            eligibility,
            approval,
            freshness,
            preflight,
            target,
            targetHealthy,
            capabilitiesOk,
            existingLock,
            draft.Id,
            productionConfirmed,
            now);

        var events = new List<DeploymentEvent>(draft.Events)
        {
            new(
                Guid.NewGuid(),
                DeploymentEventKind.DeploymentValidationStarted,
                actor.Trim(),
                now,
                draft.Id,
                plan.Id,
                plan.PlanFingerprint,
                plan.TargetEnvironmentId,
                approval?.Id),
        };

        if (!validation.Passed)
        {
            events.Add(new DeploymentEvent(
                Guid.NewGuid(),
                DeploymentEventKind.DeploymentFailed,
                actor.Trim(),
                DateTimeOffset.UtcNow,
                draft.Id,
                plan.Id,
                plan.PlanFingerprint,
                plan.TargetEnvironmentId,
                approval?.Id,
                failureCode: validation.FailureCode,
                reason: string.Join("; ", validation.Reasons)));
            Deployment denied = draft.With(
                status: DeploymentStatus.Failed,
                completedUtc: DateTimeOffset.UtcNow,
                events: events,
                failureCode: validation.FailureCode,
                failureMessage: string.Join("; ", validation.Reasons));
            return await _deployments.SaveAsync(denied, cancellationToken).ConfigureAwait(false);
        }

        events.Add(new DeploymentEvent(
            Guid.NewGuid(),
            DeploymentEventKind.DeploymentValidationPassed,
            actor.Trim(),
            DateTimeOffset.UtcNow,
            draft.Id,
            plan.Id,
            plan.PlanFingerprint,
            plan.TargetEnvironmentId,
            approval?.Id));

        Deployment pending = draft.With(status: DeploymentStatus.Validating, events: events);
        pending = await _deployments.SaveAsync(pending, cancellationToken).ConfigureAwait(false);

        var lockModel = new DeploymentLock(
            plan.TargetEnvironmentId,
            pending.Id,
            actor.Trim(),
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.Add(_policy.LockLease),
            plan.TargetRemoteIdentity,
            fencingToken: 1,
            coordinatorNodeIdentity: _localNode?.NodeIdentity);
        DeploymentLock? acquired = await _deployments.TryAcquireLockAsync(lockModel, cancellationToken).ConfigureAwait(false);
        if (acquired is null)
        {
            Deployment lockedFail = pending.With(
                status: DeploymentStatus.Failed,
                completedUtc: DateTimeOffset.UtcNow,
                events: pending.Events.Concat(
                [
                    new DeploymentEvent(
                        Guid.NewGuid(),
                        DeploymentEventKind.DeploymentFailed,
                        actor.Trim(),
                        DateTimeOffset.UtcNow,
                        pending.Id,
                        plan.Id,
                        plan.PlanFingerprint,
                        plan.TargetEnvironmentId,
                        approval?.Id,
                        failureCode: DeploymentFailureCode.TargetLocked,
                        reason: "TargetDeploymentLocked"),
                ]).ToArray(),
                failureCode: DeploymentFailureCode.TargetLocked,
                failureMessage: "TargetDeploymentLocked");
            Deployment? saved = await _deployments.TryUpdateAsync(lockedFail, pending.ConcurrencyToken, cancellationToken)
                .ConfigureAwait(false);
            return saved ?? lockedFail;
        }

        long fencingToken = acquired.FencingToken;
        _logger.LogInformation(
            "ENV-13 lock acquired deployment={DeploymentId} target={TargetId} fence={Fence} coordinator={Coordinator}",
            pending.Id,
            plan.TargetEnvironmentId,
            fencingToken,
            acquired.CoordinatorNodeIdentity);

        events = pending.Events.Concat(
        [
            new DeploymentEvent(
                Guid.NewGuid(),
                DeploymentEventKind.LockAcquired,
                actor.Trim(),
                DateTimeOffset.UtcNow,
                pending.Id,
                plan.Id,
                plan.PlanFingerprint,
                plan.TargetEnvironmentId,
                approval?.Id),
            new DeploymentEvent(
                Guid.NewGuid(),
                DeploymentEventKind.DeploymentStarted,
                actor.Trim(),
                DateTimeOffset.UtcNow,
                pending.Id,
                plan.Id,
                plan.PlanFingerprint,
                plan.TargetEnvironmentId,
                approval?.Id),
        ]).ToList();

        Deployment running = pending.With(status: DeploymentStatus.Running, events: events);
        running = await _deployments.TryUpdateAsync(running, pending.ConcurrencyToken, cancellationToken).ConfigureAwait(false)
                  ?? running;

        EnvironmentSnapshot? sourceSnapshot = await _snapshots
            .GetBySnapshotIdAsync(plan.SourceSnapshotId, cancellationToken)
            .ConfigureAwait(false);
        EnvironmentSnapshot? targetSnapshot = await _snapshots
            .GetBySnapshotIdAsync(plan.TargetSnapshotId, cancellationToken)
            .ConfigureAwait(false);

        // ENV-11: fail closed before first mutation when recovery baseline cannot be established.
        if (targetSnapshot is null
            || targetSnapshot.Status != SnapshotCaptureStatus.Completed
            || string.IsNullOrWhiteSpace(targetSnapshot.StateFingerprint))
        {
            _logger.LogError(
                "ENV-09 refusing execution: recovery baseline missing for plan {PlanId} targetSnapshotId={TargetSnapshotId}",
                plan.Id,
                plan.TargetSnapshotId);
            Deployment baselineFail = running.With(
                status: DeploymentStatus.Failed,
                completedUtc: DateTimeOffset.UtcNow,
                events: running.Events.Concat(
                [
                    new DeploymentEvent(
                        Guid.NewGuid(),
                        DeploymentEventKind.DeploymentFailed,
                        actor.Trim(),
                        DateTimeOffset.UtcNow,
                        running.Id,
                        plan.Id,
                        plan.PlanFingerprint,
                        plan.TargetEnvironmentId,
                        approval?.Id,
                        failureCode: DeploymentFailureCode.RecoveryBaselineMissing,
                        reason: "RecoveryBaselineMissing: target baseline snapshot is missing or incomplete."),
                    new DeploymentEvent(
                        Guid.NewGuid(),
                        DeploymentEventKind.LockReleased,
                        actor.Trim(),
                        DateTimeOffset.UtcNow,
                        running.Id,
                        plan.Id,
                        plan.PlanFingerprint,
                        plan.TargetEnvironmentId,
                        approval?.Id),
                ]).ToArray(),
                failureCode: DeploymentFailureCode.RecoveryBaselineMissing,
                failureMessage: "RecoveryBaselineMissing");
            Deployment? savedBaselineFail = await _deployments
                .TryUpdateAsync(baselineFail, running.ConcurrencyToken, cancellationToken)
                .ConfigureAwait(false);
            await _deployments
                .ReleaseLockAsync(plan.TargetEnvironmentId, running.Id, fencingToken, cancellationToken)
                .ConfigureAwait(false);
            return savedBaselineFail ?? baselineFail;
        }

        if (target is not null)
        {
            // Integrity validation uses SnapshotIntegrityValidator via local health path when available;
            // fail closed if baseline fingerprint does not match recomputed state.
            string recomputed = SnapshotFingerprint.ComputeSnapshotFingerprint(
                targetSnapshot.SchemaVersion,
                targetSnapshot.Items);
            if (!string.Equals(recomputed, targetSnapshot.StateFingerprint, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogError(
                    "ENV-09 refusing execution: recovery baseline integrity invalid for plan {PlanId} snapshot={SnapshotId}",
                    plan.Id,
                    targetSnapshot.SnapshotId);
                Deployment integrityFail = running.With(
                    status: DeploymentStatus.Failed,
                    completedUtc: DateTimeOffset.UtcNow,
                    events: running.Events.Concat(
                    [
                        new DeploymentEvent(
                            Guid.NewGuid(),
                            DeploymentEventKind.DeploymentFailed,
                            actor.Trim(),
                            DateTimeOffset.UtcNow,
                            running.Id,
                            plan.Id,
                            plan.PlanFingerprint,
                            plan.TargetEnvironmentId,
                            approval?.Id,
                            failureCode: DeploymentFailureCode.PlanInvalid,
                            reason: "RecoveryBaselineMissing: target baseline snapshot failed integrity validation."),
                        new DeploymentEvent(
                            Guid.NewGuid(),
                            DeploymentEventKind.LockReleased,
                            actor.Trim(),
                            DateTimeOffset.UtcNow,
                            running.Id,
                            plan.Id,
                            plan.PlanFingerprint,
                            plan.TargetEnvironmentId,
                            approval?.Id),
                    ]).ToArray(),
                    failureCode: DeploymentFailureCode.PlanInvalid,
                    failureMessage: "RecoveryBaselineMissing");
                Deployment? savedIntegrityFail = await _deployments
                    .TryUpdateAsync(integrityFail, running.ConcurrencyToken, cancellationToken)
                    .ConfigureAwait(false);
                await _deployments
                    .ReleaseLockAsync(plan.TargetEnvironmentId, running.Id, fencingToken, cancellationToken)
                    .ConfigureAwait(false);
                return savedIntegrityFail ?? integrityFail;
            }
        }

        var stepStates = running.Steps.ToList();
        bool anyMutationSucceeded = false;
        DeploymentFailureCode terminalFailure = DeploymentFailureCode.None;
        string? terminalMessage = null;

        try
        {
            foreach (PromotionPlanStepPair pair in plan.Steps.OrderBy(s => s.Sequence)
                         .Select(ps => new PromotionPlanStepPair(ps, stepStates.First(ds => ds.PlanStepId == ps.Id))))
            {
                cancellationToken.ThrowIfCancellationRequested();

                // ENV-13: stale coordinator must not mutate after lease transfer.
                bool fenceValid = await _deployments
                    .ValidateFenceAsync(plan.TargetEnvironmentId, running.Id, fencingToken, cancellationToken)
                    .ConfigureAwait(false);
                if (!fenceValid)
                {
                    _logger.LogError(
                        "ENV-13 fencing denied mutation deployment={DeploymentId} fence={Fence} — ownership lost",
                        running.Id,
                        fencingToken);
                    terminalFailure = DeploymentFailureCode.TargetLocked;
                    terminalMessage = "FencedOut: coordinator no longer owns the execution lock.";
                    MarkRemainingSkipped(stepStates, 0, DeploymentStepStatus.Skipped);
                    goto Finalize;
                }

                _ = await _deployments.TryRenewLockAsync(
                        plan.TargetEnvironmentId,
                        running.Id,
                        fencingToken,
                        DateTimeOffset.UtcNow.Add(_policy.LockLease),
                        cancellationToken)
                    .ConfigureAwait(false);

                Deployment? latest = await _deployments.GetByIdAsync(running.Id, cancellationToken).ConfigureAwait(false);
                if (latest?.CancellationRequested == true)
                {
                    terminalFailure = DeploymentFailureCode.Cancelled;
                    terminalMessage = "Cancellation requested.";
                    MarkRemainingSkipped(stepStates, pair.DeploymentStep.Sequence, DeploymentStepStatus.Cancelled);
                    break;
                }

                DeploymentStep depStep = pair.DeploymentStep;
                PromotionStep planStep = pair.PlanStep;
                DateTimeOffset stepStart = DateTimeOffset.UtcNow;
                depStep = depStep.WithStatus(DeploymentStepStatus.Validating, startedUtc: stepStart);
                ReplaceStep(stepStates, depStep);
                running = await PersistStepsAsync(running, stepStates, cancellationToken).ConfigureAwait(false);

                events = running.Events.Concat(
                [
                    new DeploymentEvent(
                        Guid.NewGuid(),
                        DeploymentEventKind.StepStarted,
                        actor.Trim(),
                        stepStart,
                        running.Id,
                        plan.Id,
                        plan.PlanFingerprint,
                        plan.TargetEnvironmentId,
                        approval?.Id,
                        depStep.Id,
                        depStep.Sequence),
                ]).ToList();
                running = running.With(events: events);
                running = await PersistStepsAsync(running, stepStates, cancellationToken).ConfigureAwait(false);

                if (planStep.Operation == PlanOperation.NoOp)
                {
                    depStep = depStep.WithStatus(
                        DeploymentStepStatus.Succeeded,
                        completedUtc: DateTimeOffset.UtcNow,
                        result: new StepResult(true, planStep.Operation, planStep.Kind, depStep.Identity, null, null, null, "NoOp"));
                    ReplaceStep(stepStates, depStep);
                    continue;
                }

                // Runtime dependency verification
                foreach (string depKey in planStep.DependencyStepStableKeys)
                {
                    PromotionStep? depPlanStep = plan.Steps.FirstOrDefault(s =>
                        string.Equals(s.DifferenceStableKey, depKey, StringComparison.Ordinal));
                    if (depPlanStep is null)
                    {
                        continue;
                    }

                    DeploymentStep? prior = stepStates.FirstOrDefault(s => s.PlanStepId == depPlanStep.Id);
                    if (prior is { Status: DeploymentStepStatus.Succeeded })
                    {
                        if (IsOwnerAppliedComposition(depPlanStep))
                        {
                            continue;
                        }

                        MutationInspectResult depInspect = await _mutations
                            .InspectAsync(depPlanStep.Kind, prior.Identity, depPlanStep.LogicalIdentity, cancellationToken)
                            .ConfigureAwait(false);
                        if (!depInspect.Exists && depPlanStep.Operation != PlanOperation.Delete)
                        {
                            terminalFailure = DeploymentFailureCode.DependencyMissing;
                            terminalMessage = $"DependencyMissing:{depKey}";
                            depStep = depStep.WithStatus(
                                DeploymentStepStatus.Failed,
                                completedUtc: DateTimeOffset.UtcNow,
                                failureCode: terminalFailure,
                                failureMessage: terminalMessage);
                            ReplaceStep(stepStates, depStep);
                            MarkRemainingSkipped(stepStates, depStep.Sequence + 1, DeploymentStepStatus.Skipped);
                            goto Finalize;
                        }
                    }
                }

                depStep = depStep.WithStatus(DeploymentStepStatus.Running);
                ReplaceStep(stepStates, depStep);
                running = await PersistStepsAsync(running, stepStates, cancellationToken).ConfigureAwait(false);

                string? expectedFp = planStep.Preconditions
                    .FirstOrDefault(p => p.Code == "ExpectedTargetFingerprint")?.Evidence;
                string? sourceCanonical = ResolveSourceCanonical(sourceSnapshot, planStep);
                string? logicalAlias = ResolveLogicalAlias(planStep);

                var sw = Stopwatch.StartNew();
                string updateFingerprint = expectedFp ?? targetSnapshot?.Items.FirstOrDefault(i =>
                    string.Equals(i.StableKey, planStep.DifferenceStableKey, StringComparison.Ordinal))?.Fingerprint
                    ?? string.Empty;
                StepResult result = IsOwnerAppliedComposition(planStep)
                    ? new StepResult(
                        true,
                        planStep.Operation,
                        planStep.Kind,
                        depStep.Identity,
                        null,
                        null,
                        null,
                        "Composition relationship is applied by the owning content type.")
                    : target is not null && !IsLocalTarget(target)
                    ? await ApplyRemoteStepAsync(
                        target,
                        running.Id,
                        plan,
                        planStep,
                        depStep.Identity,
                        depStep.PlanStepFingerprint,
                        logicalAlias,
                        sourceCanonical,
                        planStep.Operation == PlanOperation.Update ? updateFingerprint : expectedFp,
                        cancellationToken).ConfigureAwait(false)
                    : planStep.Operation switch
                    {
                        PlanOperation.Create => await _mutations.CreateAsync(
                            planStep.Kind,
                            depStep.Identity,
                            logicalAlias,
                            sourceCanonical ?? string.Empty,
                            cancellationToken).ConfigureAwait(false),
                        PlanOperation.Update => await _mutations.UpdateAsync(
                            planStep.Kind,
                            depStep.Identity,
                            logicalAlias,
                            updateFingerprint,
                            sourceCanonical ?? string.Empty,
                            cancellationToken).ConfigureAwait(false),
                        PlanOperation.Delete => await _mutations.DeleteAsync(
                            planStep.Kind,
                            depStep.Identity,
                            logicalAlias,
                            expectedFp ?? string.Empty,
                            cancellationToken).ConfigureAwait(false),
                        _ => new StepResult(false, planStep.Operation, planStep.Kind, depStep.Identity, null, null, null,
                            "Unsupported operation", DeploymentFailureCode.CapabilityUnsupported),
                    };
                sw.Stop();

                _logger.LogInformation(
                    "ENV-09 step {Sequence} {Operation} {Kind} deployment={DeploymentId} plan={PlanId} status={Success} durationMs={DurationMs} failure={Failure}",
                    depStep.Sequence,
                    planStep.Operation,
                    planStep.Kind,
                    running.Id,
                    plan.Id,
                    result.Success,
                    sw.ElapsedMilliseconds,
                    result.FailureCode);

                // Persist local receipt for replay/idempotency
                await _deployments.SaveReceiptAsync(
                    new RemoteExecutionReceipt(
                        running.Id,
                        depStep.PlanStepFingerprint,
                        plan.TargetRemoteIdentity ?? plan.TargetEnvironmentId.ToString("D"),
                        result.Success ? DeploymentStepStatus.Succeeded : DeploymentStepStatus.Failed,
                        result,
                        DateTimeOffset.UtcNow),
                    cancellationToken).ConfigureAwait(false);

                if (result.Success)
                {
                    anyMutationSucceeded = true;
                    depStep = depStep.WithStatus(
                        DeploymentStepStatus.Succeeded,
                        completedUtc: DateTimeOffset.UtcNow,
                        result: result);
                    ReplaceStep(stepStates, depStep);
                    events = running.Events.Concat(
                    [
                        new DeploymentEvent(
                            Guid.NewGuid(),
                            DeploymentEventKind.StepSucceeded,
                            actor.Trim(),
                            DateTimeOffset.UtcNow,
                            running.Id,
                            plan.Id,
                            plan.PlanFingerprint,
                            plan.TargetEnvironmentId,
                            approval?.Id,
                            depStep.Id,
                            depStep.Sequence),
                    ]).ToList();
                    running = running.With(events: events);
                    running = await PersistStepsAsync(running, stepStates, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    terminalFailure = result.FailureCode == DeploymentFailureCode.None
                        ? DeploymentFailureCode.MutationFailed
                        : result.FailureCode;
                    terminalMessage = result.Message;
                    depStep = depStep.WithStatus(
                        DeploymentStepStatus.Failed,
                        completedUtc: DateTimeOffset.UtcNow,
                        result: result,
                        failureCode: terminalFailure,
                        failureMessage: terminalMessage);
                    ReplaceStep(stepStates, depStep);
                    events = running.Events.Concat(
                    [
                        new DeploymentEvent(
                            Guid.NewGuid(),
                            DeploymentEventKind.StepFailed,
                            actor.Trim(),
                            DateTimeOffset.UtcNow,
                            running.Id,
                            plan.Id,
                            plan.PlanFingerprint,
                            plan.TargetEnvironmentId,
                            approval?.Id,
                            depStep.Id,
                            depStep.Sequence,
                            terminalFailure,
                            terminalMessage),
                    ]).ToList();
                    running = running.With(events: events);
                    if (_policy.FailFast)
                    {
                        MarkRemainingSkipped(stepStates, depStep.Sequence + 1, DeploymentStepStatus.Skipped);
                    }

                    running = await PersistStepsAsync(running, stepStates, cancellationToken).ConfigureAwait(false);
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ENV-09 unexpected failure deployment={DeploymentId}", running.Id);
            terminalFailure = DeploymentFailureCode.UnexpectedFailure;
            terminalMessage = "UnexpectedFailure";
            if (anyMutationSucceeded)
            {
                // Ambiguous / partial — do not auto-retry
                terminalFailure = DeploymentFailureCode.RecoveryRequired;
            }
        }

    Finalize:
        DeploymentStatus finalStatus = terminalFailure switch
        {
            DeploymentFailureCode.None => DeploymentStatus.Succeeded,
            DeploymentFailureCode.Cancelled => anyMutationSucceeded
                ? DeploymentStatus.PartiallyApplied
                : DeploymentStatus.Cancelled,
            DeploymentFailureCode.RecoveryRequired => DeploymentStatus.RecoveryRequired,
            _ when anyMutationSucceeded => DeploymentStatus.PartiallyApplied,
            _ => DeploymentStatus.Failed,
        };

        DeploymentEventKind finalEvent = finalStatus switch
        {
            DeploymentStatus.Succeeded => DeploymentEventKind.DeploymentSucceeded,
            DeploymentStatus.PartiallyApplied => DeploymentEventKind.DeploymentPartiallyApplied,
            DeploymentStatus.Cancelled => DeploymentEventKind.DeploymentCancelled,
            DeploymentStatus.RecoveryRequired => DeploymentEventKind.RecoveryRequired,
            _ => DeploymentEventKind.DeploymentFailed,
        };

        events = running.Events.Concat(
        [
            new DeploymentEvent(
                Guid.NewGuid(),
                finalEvent,
                actor.Trim(),
                DateTimeOffset.UtcNow,
                running.Id,
                plan.Id,
                plan.PlanFingerprint,
                plan.TargetEnvironmentId,
                approval?.Id,
                failureCode: terminalFailure,
                reason: terminalMessage),
            new DeploymentEvent(
                Guid.NewGuid(),
                DeploymentEventKind.LockReleased,
                actor.Trim(),
                DateTimeOffset.UtcNow,
                running.Id,
                plan.Id,
                plan.PlanFingerprint,
                plan.TargetEnvironmentId,
                approval?.Id),
        ]).ToList();

        Deployment finished = running.With(
            status: finalStatus,
            completedUtc: DateTimeOffset.UtcNow,
            steps: stepStates,
            events: events,
            failureCode: terminalFailure,
            failureMessage: terminalMessage);
        Deployment? savedFinal = await _deployments
            .TryUpdateAsync(finished, running.ConcurrencyToken, cancellationToken)
            .ConfigureAwait(false);
        await _deployments
            .ReleaseLockAsync(plan.TargetEnvironmentId, running.Id, fencingToken, cancellationToken)
            .ConfigureAwait(false);
        return savedFinal ?? finished;
    }

    public Task<Deployment?> GetAsync(Guid deploymentId, CancellationToken cancellationToken = default) =>
        _deployments.GetByIdAsync(deploymentId, cancellationToken);

    public Task<IReadOnlyList<Deployment>> ListAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        Guid? planId = null,
        DeploymentStatus? status = null,
        bool? activeOnly = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        _deployments.ListAsync(sourceEnvironmentId, targetEnvironmentId, planId, status, activeOnly, skip, take, cancellationToken);

    public Task<int> CountAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        Guid? planId = null,
        DeploymentStatus? status = null,
        bool? activeOnly = null,
        CancellationToken cancellationToken = default) =>
        _deployments.CountAsync(sourceEnvironmentId, targetEnvironmentId, planId, status, activeOnly, cancellationToken);

    public async Task<IReadOnlyList<DeploymentStep>> GetStepsAsync(Guid deploymentId, CancellationToken cancellationToken = default)
    {
        Deployment deployment = await _deployments.GetByIdAsync(deploymentId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Deployment '{deploymentId}' was not found.");
        return deployment.Steps;
    }

    public async Task<IReadOnlyList<DeploymentEvent>> GetEventsAsync(Guid deploymentId, CancellationToken cancellationToken = default)
    {
        Deployment deployment = await _deployments.GetByIdAsync(deploymentId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Deployment '{deploymentId}' was not found.");
        return deployment.Events;
    }

    public async Task<Deployment> CancelAsync(Guid deploymentId, string actor, CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        Deployment deployment = await _deployments.GetByIdAsync(deploymentId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Deployment '{deploymentId}' was not found.");
        if (deployment.IsTerminal)
        {
            return deployment;
        }

        var evt = new DeploymentEvent(
            Guid.NewGuid(),
            DeploymentEventKind.DeploymentCancelled,
            actor.Trim(),
            DateTimeOffset.UtcNow,
            deployment.Id,
            deployment.PlanId,
            deployment.PlanFingerprint,
            deployment.TargetEnvironmentId,
            deployment.ApprovalRequestId,
            failureCode: DeploymentFailureCode.Cancelled,
            reason: "Cancellation requested. Current operation may finish; no additional steps will start. Cancellation does not roll back applied steps.");
        Deployment updated = deployment.With(
            cancellationRequested: true,
            events: deployment.Events.Concat([evt]).ToArray());
        return await _deployments.TryUpdateAsync(updated, deployment.ConcurrencyToken, cancellationToken).ConfigureAwait(false)
               ?? updated;
    }

    private async Task<Deployment> PersistStepsAsync(
        Deployment deployment,
        List<DeploymentStep> steps,
        CancellationToken cancellationToken)
    {
        Deployment updated = deployment.With(steps: steps);
        return await _deployments.TryUpdateAsync(updated, deployment.ConcurrencyToken, cancellationToken).ConfigureAwait(false)
               ?? updated;
    }

    private static void ReplaceStep(List<DeploymentStep> steps, DeploymentStep step)
    {
        int idx = steps.FindIndex(s => s.Id == step.Id);
        if (idx >= 0)
        {
            steps[idx] = step;
        }
    }

    private static void MarkRemainingSkipped(List<DeploymentStep> steps, int fromSequenceInclusive, DeploymentStepStatus status)
    {
        for (int i = 0; i < steps.Count; i++)
        {
            if (steps[i].Sequence >= fromSequenceInclusive
                && steps[i].Status is DeploymentStepStatus.Pending or DeploymentStepStatus.Validating)
            {
                steps[i] = steps[i].WithStatus(status, completedUtc: DateTimeOffset.UtcNow);
            }
        }
    }

    private static bool IsOwnerAppliedComposition(PromotionStep step) =>
        step.Kind == SnapshotItemKind.Composition
        && step.Operation is PlanOperation.Create or PlanOperation.Update;

    private bool IsLocalTarget(ManagedEnvironment environment)
    {
        string localIdentity = _options.CurrentValue.LocalIdentity?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(environment.Connection.VerifiedRemoteIdentity)
            && string.Equals(environment.Connection.VerifiedRemoteIdentity, localIdentity, StringComparison.Ordinal))
        {
            return true;
        }

        if (environment.Type == EnvironmentType.Local && environment.Endpoint is null)
        {
            return true;
        }

        if (environment.Endpoint is not null
            && RemoteEndpointValidator.IsLoopbackHost(environment.Endpoint.Host)
            && string.Equals(environment.Connection.ExpectedRemoteIdentity, localIdentity, StringComparison.Ordinal))
        {
            return true;
        }

        return environment.Endpoint is null;
    }

    private async Task<StepResult> ApplyRemoteStepAsync(
        ManagedEnvironment target,
        Guid deploymentId,
        PromotionPlan plan,
        PromotionStep planStep,
        string identity,
        string stepFingerprint,
        string? logicalAlias,
        string? sourceCanonical,
        string? expectedFingerprint,
        CancellationToken cancellationToken)
    {
        if (target.Endpoint is null)
        {
            return new StepResult(
                false, planStep.Operation, planStep.Kind, identity, null, expectedFingerprint, null,
                "Remote endpoint is not configured.", DeploymentFailureCode.PlanInvalid);
        }

        if (planStep.Operation is PlanOperation.Create or PlanOperation.Update
            && string.IsNullOrWhiteSpace(sourceCanonical))
        {
            return new StepResult(
                false, planStep.Operation, planStep.Kind, identity, null, expectedFingerprint, null,
                "Source canonical payload is missing.", DeploymentFailureCode.PlanInvalid);
        }

        string? apiKey = null;
        if (target.Connection.AuthenticationType == AuthenticationType.ApiKey)
        {
            if (string.IsNullOrWhiteSpace(target.Connection.CredentialReference))
            {
                return new StepResult(
                    false, planStep.Operation, planStep.Kind, identity, null, expectedFingerprint, null,
                    "API key is not configured for the target.", DeploymentFailureCode.PlanInvalid);
            }

            apiKey = await _credentials
                .GetApiKeyAsync(target.Id, target.Connection.CredentialReference, cancellationToken)
                .ConfigureAwait(false);
        }

        return await _remoteSteps.ExecuteAsync(
            new RemoteConnectionRequest(target.Endpoint, target.Connection.AuthenticationType, apiKey),
            new RemoteMutationStepRequest(
                deploymentId,
                stepFingerprint,
                plan.TargetRemoteIdentity ?? target.Connection.VerifiedRemoteIdentity ?? target.Connection.ExpectedRemoteIdentity ?? string.Empty,
                planStep.Operation,
                planStep.Kind,
                identity,
                logicalAlias,
                expectedFingerprint,
                sourceCanonical),
            cancellationToken).ConfigureAwait(false);
    }

    private static string? ResolveSourceCanonical(EnvironmentSnapshot? sourceSnapshot, PromotionStep step)
    {
        if (sourceSnapshot is null)
        {
            return null;
        }

        string? alias = ResolveLogicalAlias(step);
        SnapshotItem? item = sourceSnapshot.Items.FirstOrDefault(i =>
            string.Equals(i.StableKey, step.DifferenceStableKey, StringComparison.Ordinal)
            || string.Equals(i.StableKey, step.SourceIdentity, StringComparison.Ordinal)
            || (!string.IsNullOrWhiteSpace(alias)
                && string.Equals(i.LogicalAlias, alias, StringComparison.OrdinalIgnoreCase)));
        return item?.CanonicalData;
    }

    /// <summary>
    /// Comparison LogicalIdentity is <c>kind:alias</c>. Adapters expect the raw alias/name.
    /// </summary>
    private static string? ResolveLogicalAlias(PromotionStep step)
    {
        string? logical = step.LogicalIdentity;
        if (string.IsNullOrWhiteSpace(logical))
        {
            return null;
        }

        int idx = logical.IndexOf(':');
        return idx >= 0 ? logical[(idx + 1)..] : logical;
    }

    private readonly record struct PromotionPlanStepPair(PromotionStep PlanStep, DeploymentStep DeploymentStep);
}
