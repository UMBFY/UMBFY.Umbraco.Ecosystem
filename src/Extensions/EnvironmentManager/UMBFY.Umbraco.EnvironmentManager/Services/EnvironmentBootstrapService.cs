using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Bootstrap;
using UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// Fresh bootstrap planning. Reuses comparison + <see cref="PromotionPlanEngine"/> via
/// <see cref="IEnvironmentPromotionPlanService"/> with <see cref="PlanSelection.All"/>.
/// </summary>
public sealed class EnvironmentBootstrapService : IEnvironmentBootstrapService
{
    private readonly IEnvironmentRegistry _registry;
    private readonly ISnapshotStore _snapshots;
    private readonly ISnapshotCaptureService _capture;
    private readonly IEnvironmentCapabilityCatalog _capabilities;
    private readonly IEnvironmentComparisonService _comparisons;
    private readonly IEnvironmentPromotionPlanService _plans;
    private readonly IPromotionRouteService _routes;

    public EnvironmentBootstrapService(
        IEnvironmentRegistry registry,
        ISnapshotStore snapshots,
        ISnapshotCaptureService capture,
        IEnvironmentCapabilityCatalog capabilities,
        IEnvironmentComparisonService comparisons,
        IEnvironmentPromotionPlanService plans,
        IPromotionRouteService routes)
    {
        _registry = Ensure.NotNull(registry, nameof(registry));
        _snapshots = Ensure.NotNull(snapshots, nameof(snapshots));
        _capture = Ensure.NotNull(capture, nameof(capture));
        _capabilities = Ensure.NotNull(capabilities, nameof(capabilities));
        _comparisons = Ensure.NotNull(comparisons, nameof(comparisons));
        _plans = Ensure.NotNull(plans, nameof(plans));
        _routes = Ensure.NotNull(routes, nameof(routes));
    }

    public async Task<BootstrapPreview> PreviewAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        string actor,
        CancellationToken cancellationToken = default)
    {
        actor = Ensure.NotEmpty(actor, nameof(actor));
        (ManagedEnvironment source, ManagedEnvironment target, EnvironmentSnapshot? sourceSnap, EnvironmentSnapshot? targetSnap) =
            await ResolvePairAsync(sourceEnvironmentId, targetEnvironmentId, captureIfMissing: true, actor, cancellationToken)
                .ConfigureAwait(false);

        EnvironmentCapabilitySet sourceCaps = await _capabilities.GetAsync(source.Id, cancellationToken).ConfigureAwait(false);
        EnvironmentCapabilitySet targetCaps = await _capabilities.GetAsync(target.Id, cancellationToken).ConfigureAwait(false);

        BootstrapPreview preview = BootstrapCandidateEvaluator.Evaluate(
            source,
            target,
            sourceSnap,
            targetSnap,
            sourceCaps,
            targetCaps,
            EnvironmentManagerConstants.BootstrapNearZeroManagedItemThreshold);

        PromotionRouteValidation routeValidation = await _routes
            .ValidateRouteAsync(source.Id, target.Id, cancellationToken)
            .ConfigureAwait(false);

        if (!routeValidation.IsAllowed)
        {
            return new BootstrapPreview(
                preview.SourceEnvironmentId,
                preview.TargetEnvironmentId,
                preview.SourceSnapshotId,
                preview.TargetSnapshotId,
                preview.SourceItemCountsByKind,
                preview.TargetItemCountsByKind,
                preview.SourceManagedItemCount,
                preview.TargetManagedItemCount,
                isBootstrapCandidate: false,
                BootstrapReadiness.Blocked,
                preview.UnsupportedRequiredOperations,
                preview.BlockingReasons.Append(routeValidation.Message).ToArray(),
                preview.Warnings);
        }

        if (routeValidation.Status == PromotionRouteValidationStatus.AllowedWithWarning)
        {
            return new BootstrapPreview(
                preview.SourceEnvironmentId,
                preview.TargetEnvironmentId,
                preview.SourceSnapshotId,
                preview.TargetSnapshotId,
                preview.SourceItemCountsByKind,
                preview.TargetItemCountsByKind,
                preview.SourceManagedItemCount,
                preview.TargetManagedItemCount,
                preview.IsBootstrapCandidate,
                preview.Readiness,
                preview.UnsupportedRequiredOperations,
                preview.BlockingReasons,
                preview.Warnings.Append(routeValidation.Message).ToArray());
        }

        return preview;
    }

    public async Task<PromotionPlan> GenerateBootstrapPlanAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        string actor,
        CancellationToken cancellationToken = default)
    {
        actor = Ensure.NotEmpty(actor, nameof(actor));
        BootstrapPreview preview = await PreviewAsync(sourceEnvironmentId, targetEnvironmentId, actor, cancellationToken)
            .ConfigureAwait(false);

        if (preview.Readiness == BootstrapReadiness.NotCandidate)
        {
            throw new InvalidOperationException(
                "Target is not a bootstrap candidate. " + string.Join(" ", preview.BlockingReasons));
        }

        if (preview.Readiness == BootstrapReadiness.Blocked)
        {
            throw new InvalidOperationException(
                "Bootstrap is blocked. " + string.Join(" ", preview.BlockingReasons));
        }

        if (preview.SourceSnapshotId is null || preview.TargetSnapshotId is null)
        {
            throw new InvalidOperationException("Bootstrap requires completed source and target snapshots.");
        }

        EnvironmentComparison comparison = await _comparisons
            .CompareAsync(
                new ComparisonRequest(
                    sourceEnvironmentId,
                    targetEnvironmentId,
                    preview.SourceSnapshotId,
                    preview.TargetSnapshotId,
                    UseLatestSuccessfulSnapshots: false),
                actor,
                cancellationToken)
            .ConfigureAwait(false);

        // Same mutation engine path as normal planning — PlanSelection.All().
        return await _plans
            .CreateAsync(comparison.Id, PlanSelection.All(), createdBy: actor, persist: true, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<(ManagedEnvironment Source, ManagedEnvironment Target, EnvironmentSnapshot? SourceSnap, EnvironmentSnapshot? TargetSnap)>
        ResolvePairAsync(
            Guid sourceEnvironmentId,
            Guid targetEnvironmentId,
            bool captureIfMissing,
            string actor,
            CancellationToken cancellationToken)
    {
        if (sourceEnvironmentId == targetEnvironmentId)
        {
            throw new InvalidOperationException("Source and target environments must differ.");
        }

        ManagedEnvironment source = await _registry.GetByIdAsync(sourceEnvironmentId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Source environment '{sourceEnvironmentId:D}' was not found.");
        ManagedEnvironment target = await _registry.GetByIdAsync(targetEnvironmentId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Target environment '{targetEnvironmentId:D}' was not found.");

        EnvironmentSnapshot? sourceSnap = await _snapshots
            .GetLatestSuccessfulAsync(sourceEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        EnvironmentSnapshot? targetSnap = await _snapshots
            .GetLatestSuccessfulAsync(targetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);

        if (captureIfMissing && sourceSnap is null)
        {
            sourceSnap = await _capture
                .CaptureAsync(sourceEnvironmentId, actor, cancellationToken)
                .ConfigureAwait(false);
            if (sourceSnap.Status != SnapshotCaptureStatus.Completed)
            {
                sourceSnap = null;
            }
        }

        if (captureIfMissing && targetSnap is null)
        {
            targetSnap = await _capture
                .CaptureAsync(targetEnvironmentId, actor, cancellationToken)
                .ConfigureAwait(false);
            if (targetSnap.Status != SnapshotCaptureStatus.Completed)
            {
                targetSnap = null;
            }
        }

        return (source, target, sourceSnap, targetSnap);
    }
}
