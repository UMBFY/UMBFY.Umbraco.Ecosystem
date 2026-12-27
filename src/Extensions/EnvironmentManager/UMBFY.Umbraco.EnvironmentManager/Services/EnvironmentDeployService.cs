using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Deploy;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <inheritdoc />
public sealed class EnvironmentDeployService(
    IEnvironmentRegistry registry,
    IEnvironmentProbe probe,
    ISnapshotCaptureService snapshots,
    ISnapshotStore snapshotStore,
    DependencyAnalysisEngine dependencies,
    IEnvironmentComparisonService comparisons,
    IEnvironmentPromotionPlanService plans,
    IEnvironmentApprovalService approvals,
    IApprovalRequestStore approvalStore,
    IEnvironmentPromotionExecutionService execution,
    IEnvironmentDeploymentVerificationService verification,
    IPromotionRouteService routes,
    IDeploymentRuleResolver rules,
    IOptionsMonitor<EnvironmentManagerOptions> options,
    ILogger<EnvironmentDeployService> logger) : IEnvironmentDeployService
{
    private const string ReviewAgainMessage =
        "Something changed on one of the sites since you reviewed it. Nothing was deployed. Compare again and review the changes.";

    public async Task<DeployPreview> PreviewAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        DeployActor actor,
        ContentScope? content = null,
        CancellationToken cancellationToken = default)
    {
        DeploymentRule rule = await rules.ResolveAsync(targetEnvironmentId, cancellationToken).ConfigureAwait(false);
        ManagedEnvironment? source = await registry.GetByIdAsync(sourceEnvironmentId, cancellationToken).ConfigureAwait(false);
        ManagedEnvironment? target = await registry.GetByIdAsync(targetEnvironmentId, cancellationToken).ConfigureAwait(false);
        if (source is null || target is null || source.Id == target.Id)
        {
            return new DeployPreview(null, [], rule, "Pick two different environments.");
        }

        (EnvironmentSnapshot? sourceNow, EnvironmentSnapshot? targetNow, string? error) =
            await CaptureBothAsync(source, target, content, actor, cancellationToken).ConfigureAwait(false);
        if (sourceNow is null || targetNow is null)
        {
            return new DeployPreview(null, [], rule, error);
        }

        EnvironmentComparison comparison = await comparisons
            .CompareAsync(
                new ComparisonRequest(source.Id, target.Id, sourceNow.SnapshotId, targetNow.SnapshotId, UseLatestSuccessfulSnapshots: false),
                actor.Name,
                cancellationToken)
            .ConfigureAwait(false);

        // What a type is composed of goes with the type, so it is not a choice of its own.
        EnvironmentDifference[] differences = comparison.Differences
            .Where(d => d.State != DifferenceState.Unchanged && d.Kind != SnapshotItemKind.Composition)
            .ToArray();
        if (content is not null)
        {
            differences = ScopedDifferences.Select(differences, dependencies.BuildGraph(sourceNow));
        }

        return new DeployPreview(
            comparison,
            differences,
            rule,
            await FindRefusalAsync(source, target, actor, cancellationToken).ConfigureAwait(false))
        {
            Warnings = content is null
                ? new Dictionary<string, string>()
                : ScopedDifferences.Warn(
                    differences,
                    await LastDeployedAsync(target.Id, cancellationToken).ConfigureAwait(false),
                    target.Name),
        };
    }

    public async Task<DeployOutcome> DeployAsync(
        DeployRequest request,
        DeployActor actor,
        CancellationToken cancellationToken = default)
    {
        string[] picked = (request.DifferenceKeys ?? [])
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (picked.Length == 0)
        {
            return DeployOutcome.Refuse("Pick at least one change to deploy.");
        }

        EnvironmentComparison? comparison = await comparisons.GetAsync(request.ComparisonId, cancellationToken).ConfigureAwait(false);
        if (comparison is null)
        {
            return new DeployOutcome(DeployStatus.ReviewAgain, "That comparison is no longer available. Compare again.", []);
        }

        DeployOutcome? notReady = await CheckSitesAsync(
                comparison.SourceEnvironmentId,
                comparison.TargetEnvironmentId,
                comparison.SourceSnapshotId,
                comparison.TargetSnapshotId,
                actor,
                cancellationToken)
            .ConfigureAwait(false);
        if (notReady is not null)
        {
            return notReady;
        }

        PromotionPlan plan = await plans
            .CreateAsync(comparison.Id, PlanSelection.Selected(picked), createdBy: actor.Name, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (plan.Blockers.Count > 0)
        {
            return DeployOutcome.Refuse(
                "These changes cannot be deployed together.",
                plan.Blockers.Select(b => b.Message).Distinct(StringComparer.Ordinal).ToArray(),
                plan);
        }

        PreflightResult preflight = await plans.RunPreflightAsync(plan.Id, cancellationToken).ConfigureAwait(false);
        if (preflight.Status == PreflightStatus.Failed)
        {
            return DeployOutcome.Refuse(
                "A check before deploying failed.",
                preflight.Blockers.Select(b => b.Message).Distinct(StringComparer.Ordinal).ToArray(),
                plan);
        }

        ApprovalRequest approval = await GetOrRequestApprovalAsync(plan, actor, cancellationToken).ConfigureAwait(false);
        if (approval.Status == ApprovalRequestStatus.Pending)
        {
            DeploymentRule rule = await rules.ResolveAsync(plan.TargetEnvironmentId, cancellationToken).ConfigureAwait(false);
            bool answersForItself = approval.Requirement.SelfApprovalAllowed
                && approval.Requirement.MinimumApprovals <= 1
                && (rule != DeploymentRule.Approval || actor.CanApprove);
            if (!answersForItself)
            {
                return new DeployOutcome(
                    DeployStatus.WaitingForApproval,
                    "Sent for approval. It can be deployed once someone with the approve permission says yes.",
                    [],
                    plan,
                    approval);
            }

            string[] toConfirm = WhatToConfirm(plan, approval, rule, picked).ToArray();
            if (toConfirm.Length > 0 && !request.Confirmed)
            {
                return new DeployOutcome(
                    DeployStatus.ConfirmationRequired,
                    "Check this before you deploy.",
                    toConfirm,
                    plan,
                    approval);
            }

            // From here the deployment belongs to the server, not to the browser tab that started it.
            approval = await approvals
                .ApproveAsync(
                    approval.Id,
                    actor.Name,
                    rule == DeploymentRule.Approval ? "Approved by the person deploying." : $"Allowed by the {rule} rule.",
                    destructiveAcknowledged: request.Confirmed,
                    criticalRiskAcknowledged: request.Confirmed,
                    CancellationToken.None)
                .ConfigureAwait(false);
        }

        return await ApplyAsync(plan, approval, actor).ConfigureAwait(false);
    }

    public async Task<DeployOutcome> RunApprovedAsync(
        Guid approvalRequestId,
        DeployActor actor,
        CancellationToken cancellationToken = default)
    {
        ApprovalRequest? approval = await approvals.GetRequestAsync(approvalRequestId, cancellationToken).ConfigureAwait(false);
        PromotionPlan? plan = approval is null
            ? null
            : await plans.GetAsync(approval.PlanId, cancellationToken).ConfigureAwait(false);
        if (approval is null || plan is null)
        {
            return DeployOutcome.Refuse("That deployment is no longer available.");
        }

        DeployOutcome? notReady = await CheckSitesAsync(
                plan.SourceEnvironmentId,
                plan.TargetEnvironmentId,
                plan.SourceSnapshotId,
                plan.TargetSnapshotId,
                actor,
                cancellationToken)
            .ConfigureAwait(false);

        // Also after a change on either site: this is what takes the approval off the waiting list.
        approval = await approvals.RevalidateAndInvalidateIfNeededAsync(plan.Id, cancellationToken).ConfigureAwait(false);
        if (notReady is not null)
        {
            return notReady;
        }

        if (approval?.Status != ApprovalRequestStatus.Approved || approval.Id != approvalRequestId)
        {
            return DeployOutcome.Refuse(
                approval?.Status == ApprovalRequestStatus.Pending
                    ? "This deployment has not been approved yet."
                    : "The approval is no longer valid. Compare again and send it for approval.",
                plan: plan);
        }

        return await ApplyAsync(plan, approval, actor).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PendingDeployment>> ListPendingAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ApprovalRequest> waiting = await approvalStore
            .ListAsync(status: ApprovalRequestStatus.Pending, take: 50, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<ApprovalRequest> approved = await approvalStore
            .ListAsync(status: ApprovalRequestStatus.Approved, take: 200, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var result = new List<PendingDeployment>();
        foreach (ApprovalRequest request in waiting
                     .Concat(approved)
                     .Where(r => ApprovalPolicyEvaluator.RuleOf(r) == DeploymentRule.Approval)
                     .OrderByDescending(r => r.RequestedUtc))
        {
            PromotionPlan? plan = await plans.GetAsync(request.PlanId, cancellationToken).ConfigureAwait(false);
            if (plan is null || plan.Status is not PlanStatus.Ready || await HasRunAsync(request, cancellationToken).ConfigureAwait(false))
            {
                continue;
            }

            result.Add(new PendingDeployment(request, plan));
        }

        return result;
    }

    private async Task<bool> HasRunAsync(ApprovalRequest request, CancellationToken cancellationToken)
    {
        if (request.Status != ApprovalRequestStatus.Approved)
        {
            return false;
        }

        IReadOnlyList<Deployment> runs = await execution
            .ListAsync(planId: request.PlanId, take: 20, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        // One that failed or was cancelled before it applied anything can be run again.
        return runs.Any(d => d.Status is not (DeploymentStatus.Failed or DeploymentStatus.Cancelled));
    }

    /// <summary>Null when both sites still are what the person reviewed and the target takes deployments.</summary>
    private async Task<DeployOutcome?> CheckSitesAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        Guid sourceSnapshotId,
        Guid targetSnapshotId,
        DeployActor actor,
        CancellationToken cancellationToken)
    {
        ManagedEnvironment? source = await registry.GetByIdAsync(sourceEnvironmentId, cancellationToken).ConfigureAwait(false);
        ManagedEnvironment? target = await registry.GetByIdAsync(targetEnvironmentId, cancellationToken).ConfigureAwait(false);
        if (source is null || target is null)
        {
            return DeployOutcome.Refuse("One of the environments has been removed.");
        }

        string? refusal = await FindRefusalAsync(source, target, actor, cancellationToken).ConfigureAwait(false);
        if (refusal is not null)
        {
            return DeployOutcome.Refuse(refusal);
        }

        foreach ((ManagedEnvironment site, Guid reviewedId) in new[] { (source, sourceSnapshotId), (target, targetSnapshotId) })
        {
            EnvironmentSnapshot? reviewed = await snapshotStore
                .GetBySnapshotIdAsync(reviewedId, cancellationToken)
                .ConfigureAwait(false);
            if (reviewed is null)
            {
                return new DeployOutcome(DeployStatus.ReviewAgain, "That comparison is no longer available. Compare again.", []);
            }

            (EnvironmentSnapshot? now, string? error) = await CaptureAsync(site, reviewed.Scope, actor, cancellationToken).ConfigureAwait(false);
            if (now is null)
            {
                return DeployOutcome.Refuse(error!);
            }

            if (!string.Equals(now.StateFingerprint, reviewed.StateFingerprint, StringComparison.Ordinal))
            {
                return new DeployOutcome(DeployStatus.ReviewAgain, ReviewAgainMessage, [$"{site.Name} changed."]);
            }
        }

        return null;
    }

    /// <summary>Why the target cannot be deployed to at the moment, whatever the changes are.</summary>
    private async Task<string?> FindRefusalAsync(
        ManagedEnvironment source,
        ManagedEnvironment target,
        DeployActor actor,
        CancellationToken cancellationToken)
    {
        if (!source.IsEnabled || !target.IsEnabled)
        {
            return $"{(source.IsEnabled ? target.Name : source.Name)} is disabled under Environments.";
        }

        PromotionRouteValidation route = await routes
            .ValidateRouteAsync(source.Id, target.Id, cancellationToken)
            .ConfigureAwait(false);
        if (!route.IsAllowed)
        {
            return route.Message;
        }

        if (DeploymentRuleResolver.IsThisSite(target, options.CurrentValue))
        {
            return null;
        }

        // Asks the target now: whether it accepts deployments can have changed since it was connected.
        ConnectionProbeResult result = await probe
            .TestConnectionAsync(target.Id, actor.Name, cancellationToken)
            .ConfigureAwait(false);
        if (result.Status is not (ConnectionStatus.Healthy or ConnectionStatus.Degraded))
        {
            return $"{target.Name} could not be reached: {result.Detail}";
        }

        ManagedEnvironment? refreshed = await registry.GetByIdAsync(target.Id, cancellationToken).ConfigureAwait(false);
        return refreshed?.Connection.DiscoveredCapabilities.Contains(
                nameof(EnvironmentCapabilityKind.AcceptDeployments),
                StringComparer.OrdinalIgnoreCase) == true
            ? null
            : $"{target.Name} only lets this site compare. On {target.Name}, open Environment Manager > Settings, "
                + "create a connection code that allows deployments, and paste it here under Environments.";
    }

    /// <summary>
    /// Captures both sites so that the two snapshots are about the same items. An item can be in the scope on one site
    /// and somewhere else on the other; without looking there, a moved page would show as a delete and a new page.
    /// </summary>
    private async Task<(EnvironmentSnapshot? Source, EnvironmentSnapshot? Target, string? Error)> CaptureBothAsync(
        ManagedEnvironment source,
        ManagedEnvironment target,
        ContentScope? content,
        DeployActor actor,
        CancellationToken cancellationToken)
    {
        ContentScope? sourceScope = content;
        var asked = new HashSet<Guid>();
        while (true)
        {
            (EnvironmentSnapshot? sourceNow, string? sourceError) =
                await CaptureAsync(source, sourceScope, actor, cancellationToken).ConfigureAwait(false);
            if (sourceNow is null)
            {
                return (null, null, sourceError);
            }

            // Linked media is what the source uses; what the target used before is not a reason to delete it there.
            ContentScope? targetScope = content is null
                ? null
                : content with
                {
                    LinkedMedia = false,
                    AlsoDocuments = ScopedDifferences.KeysOf(sourceNow, SnapshotItemKind.Content),
                    AlsoMedia = ScopedDifferences.KeysOf(sourceNow, SnapshotItemKind.Media),
                };
            (EnvironmentSnapshot? targetNow, string? targetError) =
                await CaptureAsync(target, targetScope, actor, cancellationToken).ConfigureAwait(false);
            if (targetNow is null)
            {
                return (null, null, targetError);
            }

            if (sourceScope is null)
            {
                return (sourceNow, targetNow, null);
            }

            Guid[] documents = Missing(SnapshotItemKind.Content);
            Guid[] media = Missing(SnapshotItemKind.Media);
            if (documents.Length + media.Length == 0)
            {
                return (sourceNow, targetNow, null);
            }

            asked.UnionWith(documents);
            asked.UnionWith(media);
            sourceScope = sourceScope with
            {
                AlsoDocuments = [.. sourceScope.AlsoDocuments, .. documents],
                AlsoMedia = [.. sourceScope.AlsoMedia, .. media],
            };

            Guid[] Missing(SnapshotItemKind kind) => ScopedDifferences.KeysOf(targetNow, kind)
                .Except(ScopedDifferences.KeysOf(sourceNow, kind))
                .Where(key => !asked.Contains(key))
                .ToArray();
        }
    }

    /// <summary>The state each item was left in by the last deployment to the target, by stable key.</summary>
    private async Task<IReadOnlyDictionary<string, string>> LastDeployedAsync(Guid targetId, CancellationToken cancellationToken)
    {
        IReadOnlyList<Deployment> deployments = await execution
            .ListAsync(targetEnvironmentId: targetId, take: 100, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return deployments
            .OrderBy(d => d.StartedUtc)
            .SelectMany(d => d.Steps)
            .Where(s => s.Status == DeploymentStepStatus.Succeeded && s.Result?.ObservedFingerprint is not null)
            .GroupBy(s => s.Identity, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Last().Result!.ObservedFingerprint!, StringComparer.Ordinal);
    }

    private async Task<(EnvironmentSnapshot? Snapshot, string? Error)> CaptureAsync(
        ManagedEnvironment environment,
        ContentScope? scope,
        DeployActor actor,
        CancellationToken cancellationToken)
    {
        try
        {
            EnvironmentSnapshot snapshot = await snapshots
                .CaptureAsync(environment.Id, scope, actor.Name, cancellationToken)
                .ConfigureAwait(false);
            return snapshot.Status == SnapshotCaptureStatus.Completed
                ? (snapshot, null)
                : (null, $"{environment.Name} could not be read: {snapshot.ErrorMessage ?? snapshot.ErrorCode ?? "unknown error"}");
        }
        catch (InvalidOperationException ex)
        {
            return (null, $"{environment.Name} could not be read: {ex.Message}");
        }
    }

    private async Task<ApprovalRequest> GetOrRequestApprovalAsync(
        PromotionPlan plan,
        DeployActor actor,
        CancellationToken cancellationToken)
    {
        ApprovalRequest? existing = await approvals
            .RevalidateAndInvalidateIfNeededAsync(plan.Id, cancellationToken)
            .ConfigureAwait(false);
        return existing?.Status is ApprovalRequestStatus.Pending or ApprovalRequestStatus.Approved
            ? existing
            : await approvals.RequestApprovalAsync(plan.Id, actor.Name, cancellationToken).ConfigureAwait(false);
    }

    private static IEnumerable<string> WhatToConfirm(
        PromotionPlan plan,
        ApprovalRequest approval,
        DeploymentRule rule,
        IReadOnlyCollection<string> picked)
    {
        string[] deleted = plan.Steps.Where(s => s.Operation == PlanOperation.Delete).Select(s => s.DisplayName).ToArray();
        if (deleted.Length > 0)
        {
            yield return $"Deletes from the target: {Names(deleted)}.";
        }
        else if (approval.Requirement.DestructiveAcknowledgementRequired)
        {
            yield return "Removes something the target has now, such as a property and the values stored in it.";
        }

        if (approval.Requirement.CriticalAcknowledgementRequired)
        {
            yield return "Rated critical: other parts of the target depend on what changes.";
        }

        string[] added = plan.Steps
            .Where(s => s.Operation != PlanOperation.NoOp && !picked.Contains(s.DifferenceStableKey, StringComparer.Ordinal))
            .Select(s => s.DisplayName)
            .ToArray();
        if (added.Length > 0)
        {
            yield return $"Also deploys what your selection needs: {Names(added)}.";
        }

        if (rule != DeploymentRule.Direct)
        {
            yield return $"Changes {plan.Steps.Count(s => s.Operation != PlanOperation.NoOp)} item(s) on the target.";
        }
    }

    private static string Names(IReadOnlyCollection<string> names) =>
        names.Count <= 10
            ? string.Join(", ", names)
            : $"{string.Join(", ", names.Take(10))} and {names.Count - 10} more";

    /// <summary>Applies and verifies. Takes no cancellation token on purpose.</summary>
    private async Task<DeployOutcome> ApplyAsync(PromotionPlan plan, ApprovalRequest approval, DeployActor actor)
    {
        Deployment deployment = await execution
            .ExecuteAsync(plan.Id, actor.Name, productionConfirmed: true, CancellationToken.None)
            .ConfigureAwait(false);
        if (deployment.Status != DeploymentStatus.Succeeded)
        {
            return new DeployOutcome(
                DeployStatus.Failed,
                Describe(deployment),
                string.IsNullOrWhiteSpace(deployment.FailureMessage) ? [] : [deployment.FailureMessage],
                plan,
                approval,
                deployment);
        }

        DeploymentVerification? verified = null;
        try
        {
            verified = await verification
                .VerifyAsync(deployment.Id, actor.Name, CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // The changes are on the target. Failing the request here would say they are not.
            logger.LogError(ex, "Deployment {DeploymentId} was applied, but verifying it failed.", deployment.Id);
        }

        return new DeployOutcome(
            DeployStatus.Deployed,
            verified?.Status switch
            {
                VerificationStatus.Verified => "Deployed, and checked on the target.",
                VerificationStatus.VerifiedWithWarnings => "Deployed. The check on the target has remarks.",
                VerificationStatus.Mismatch => "Deployed, but the target is not what was expected. Look at the check before you go on.",
                _ => "Deployed, but the target could not be checked afterwards.",
            },
            [],
            plan,
            approval,
            deployment,
            verified);
    }

    private static string Describe(Deployment deployment) => deployment.Status switch
    {
        DeploymentStatus.PartiallyApplied or DeploymentStatus.RecoveryRequired =>
            "Stopped part way: some changes are on the target. Open the deployment to see which, and to roll back.",
        DeploymentStatus.Cancelled => "Cancelled before anything was applied.",
        DeploymentStatus.Failed when deployment.FailureCode == DeploymentFailureCode.TargetLocked =>
            "Another deployment to this target is running. Nothing was applied. Try again when it is done.",
        DeploymentStatus.Failed => "Nothing was applied.",
        _ => "Another request is already deploying this.",
    };
}
