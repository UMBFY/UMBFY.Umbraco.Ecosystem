using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dashboard;
using UMBFY.Umbraco.EnvironmentManager.Domain.Drift;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Setup;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// Aggregates dashboard metrics from existing stores. Never fabricates counts.
/// </summary>
public sealed class EnvironmentDashboardService : IEnvironmentDashboardService
{
    private readonly IEnvironmentRegistry _registry;
    private readonly IDeploymentStore _deployments;
    private readonly IApprovalRequestStore _approvals;
    private readonly IVerificationStore _verifications;
    private readonly IDriftStore _drift;
    private readonly ISnapshotStore _snapshots;
    private readonly ISetupStateStore _setup;
    private readonly IRecoveryAssessmentStore _recoveryAssessments;
    private readonly IEnvironmentClusterProvider? _cluster;

    public EnvironmentDashboardService(
        IEnvironmentRegistry registry,
        IDeploymentStore deployments,
        IApprovalRequestStore approvals,
        IVerificationStore verifications,
        IDriftStore drift,
        ISnapshotStore snapshots,
        ISetupStateStore setup,
        IRecoveryAssessmentStore recoveryAssessments,
        IEnvironmentClusterProvider? cluster = null)
    {
        _registry = Ensure.NotNull(registry, nameof(registry));
        _deployments = Ensure.NotNull(deployments, nameof(deployments));
        _approvals = Ensure.NotNull(approvals, nameof(approvals));
        _verifications = Ensure.NotNull(verifications, nameof(verifications));
        _drift = Ensure.NotNull(drift, nameof(drift));
        _snapshots = Ensure.NotNull(snapshots, nameof(snapshots));
        _setup = Ensure.NotNull(setup, nameof(setup));
        _recoveryAssessments = Ensure.NotNull(recoveryAssessments, nameof(recoveryAssessments));
        _cluster = cluster;
    }

    public async Task<DashboardSummary> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var environments = await _registry.GetAllAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Deployment> deployments = await _deployments
            .ListAsync(take: 200, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<ApprovalRequest> approvals = await _approvals
            .ListAsync(take: 200, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<DeploymentVerification> verifications = await _verifications
            .ListAsync(take: 200, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        SetupState setup = await _setup.GetAsync(cancellationToken).ConfigureAwait(false);

        List<DashboardEnvironmentItem> envItems = [];
        int connected = 0;
        int healthy = 0;

        foreach (var env in environments)
        {
            ConnectionStatus displayStatus = ConnectionDisplayStatus.ForEnvironment(env);

            if (displayStatus is ConnectionStatus.Healthy or ConnectionStatus.Degraded)
            {
                connected++;
            }

            if (displayStatus == ConnectionStatus.Healthy)
            {
                healthy++;
            }

            var latest = await _snapshots
                .GetLatestSuccessfulAsync(env.Id, cancellationToken)
                .ConfigureAwait(false);
            DateTimeOffset? lastSnapshot = latest?.CapturedUtc;
            EnvironmentBaseline? baseline = await _drift
                .GetBaselineAsync(env.Id, cancellationToken)
                .ConfigureAwait(false);
            DriftCheck? latestDriftCheck = await _drift
                .GetLatestCheckAsync(env.Id, cancellationToken)
                .ConfigureAwait(false);
            int activeDriftFindings = await _drift
                .CountFindingsAsync(
                    env.Id,
                    status: DriftFindingStatus.Active,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            string driftStatus = latestDriftCheck?.Status.ToString()
                                 ?? (baseline is null ? DriftStatus.Unknown.ToString() : DriftStatus.Clean.ToString());

            List<string> warnings = [];
            if (latest is not null && baseline is null)
            {
                warnings.Add("Snapshot available — configure a drift baseline to enable drift detection.");
            }

            if (!env.IsEnabled)
            {
                warnings.Add("Environment is disabled.");
            }

            if (displayStatus is ConnectionStatus.Unavailable or ConnectionStatus.Unauthorized
                or ConnectionStatus.Incompatible or ConnectionStatus.IdentityMismatch)
            {
                warnings.Add($"Connection requires attention ({displayStatus}).");
            }

            if (activeDriftFindings > 0)
            {
                warnings.Add($"{activeDriftFindings} active drift finding(s).");
            }

            envItems.Add(new DashboardEnvironmentItem(
                env.Id,
                env.Name,
                env.Type.ToString(),
                displayStatus.ToString(),
                env.Connection.VerifiedRemoteIdentity,
                env.Connection.LastCheckedUtc,
                lastSnapshot,
                env.Connection.DetectedUmbracoVersion,
                env.Connection.DetectedPackageVersion,
                isLocalInstance: env.Type == EnvironmentType.Local,
                snapshotItemCount: latest?.ItemCount,
                snapshotStatus: latest?.Status.ToString(),
                driftBaselineConfigured: baseline is not null,
                driftStatus: driftStatus,
                driftActiveFindings: activeDriftFindings,
                lastSuccessfulConnectionUtc: env.Connection.LastSuccessfulConnectionUtc,
                readinessWarnings: warnings));
        }

        var now = DateTimeOffset.UtcNow;
        int active = deployments.Count(d =>
            d.Status is DeploymentStatus.Pending or DeploymentStatus.Validating or DeploymentStatus.Running);
        int succeeded = deployments.Count(d => d.Status == DeploymentStatus.Succeeded);
        int failed = deployments.Count(d => d.Status == DeploymentStatus.Failed);
        int partiallyApplied = deployments.Count(d => d.Status == DeploymentStatus.PartiallyApplied);
        int recoveryRequired = deployments.Count(d => d.Status == DeploymentStatus.RecoveryRequired);
        int verificationMismatch = verifications.Count(v => v.Status == VerificationStatus.Mismatch);
        int verifiedLast7Days = verifications.Count(v =>
            v.Status is VerificationStatus.Verified or VerificationStatus.VerifiedWithWarnings
            && (v.CompletedUtc ?? v.StartedUtc) >= now.AddDays(-7));

        var recentDeployments = deployments
            .OrderByDescending(d => d.StartedUtc)
            .Take(EnvironmentManagerConstants.DefaultDashboardRecentTake)
            .Select(d => new DashboardDeploymentItem(
                d.Id,
                d.PlanId,
                d.SourceEnvironmentId,
                d.TargetEnvironmentId,
                d.Status.ToString(),
                d.StartedUtc,
                d.CompletedUtc))
            .ToArray();

        int pendingApprovals = approvals.Count(a => a.Status == ApprovalRequestStatus.Pending);
        int highRisk = approvals.Count(a =>
            a.Status == ApprovalRequestStatus.Pending
            && a.OverallRisk is ImpactRiskLevel.High or ImpactRiskLevel.Critical);
        int stale = approvals.Count(a =>
            a.Status == ApprovalRequestStatus.Pending
            && a.ExpiresUtc is DateTimeOffset exp
            && exp < now);

        int driftEnvs = 0;
        foreach (var env in environments)
        {
            int activeFindings = await _drift
                .CountFindingsAsync(env.Id, status: DriftFindingStatus.Active, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (activeFindings > 0)
            {
                driftEnvs++;
            }
        }

        List<DashboardActivityItem> activity = [];
        foreach (var d in deployments.OrderByDescending(x => x.StartedUtc).Take(30))
        {
            activity.Add(new DashboardActivityItem(
                "Deployment",
                $"Deployment {d.Status} ({d.Id:D})",
                d.CompletedUtc ?? d.StartedUtc,
                d.Id,
                d.TargetEnvironmentId));

            foreach (var evt in d.Events.OrderByDescending(e => e.OccurredUtc).Take(3))
            {
                activity.Add(new DashboardActivityItem(
                    "DeploymentEvent",
                    evt.Reason ?? evt.Kind.ToString(),
                    evt.OccurredUtc,
                    d.Id,
                    d.TargetEnvironmentId));
            }
        }

        foreach (var a in approvals.OrderByDescending(x => x.RequestedUtc).Take(30))
        {
            activity.Add(new DashboardActivityItem(
                "Approval",
                $"Approval {a.Status} risk={a.OverallRisk}",
                a.RequestedUtc,
                a.Id,
                a.TargetEnvironmentId));
        }

        foreach (var v in verifications.OrderByDescending(x => x.StartedUtc).Take(30))
        {
            activity.Add(new DashboardActivityItem(
                "Verification",
                $"Verification {v.Status}",
                v.CompletedUtc ?? v.StartedUtc,
                v.Id,
                v.TargetEnvironmentId));
        }

        // Best-effort recovery presence (assessments tied to recovery-required deployments).
        foreach (var d in deployments.Where(x => x.Status == DeploymentStatus.RecoveryRequired).Take(10))
        {
            var assessments = await _recoveryAssessments
                .ListForDeploymentAsync(d.Id, take: 1, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            foreach (var assessment in assessments)
            {
                activity.Add(new DashboardActivityItem(
                    "Recovery",
                    $"Recovery assessment {assessment.Status}",
                    assessment.CompletedUtc,
                    assessment.Id,
                    d.TargetEnvironmentId));
            }
        }

        var recentActivity = activity
            .OrderByDescending(a => a.OccurredUtc)
            .Take(EnvironmentManagerConstants.DefaultDashboardRecentTake)
            .ToArray();

        DashboardClusterSummary? clusterSummary = null;
        if (_cluster is not null)
        {
            try
            {
                Domain.Cluster.ClusterHealthResult health = await _cluster
                    .CheckHealthAsync(cancellationToken)
                    .ConfigureAwait(false);
                clusterSummary = new DashboardClusterSummary(
                    health.Topology.LogicalEnvironmentIdentity,
                    health.Topology.ClusterMode.ToString(),
                    health.Topology.Confidence.ToString(),
                    health.Topology.HostingProvider.ToString(),
                    health.Topology.Nodes.Count,
                    health.Topology.HealthyNodeCount,
                    health.Topology.UnhealthyNodeCount,
                    health.PromotionReadiness.ToString(),
                    health.Convergence.ToString(),
                    health.Topology.SchedulingPublisherNodeIdentity,
                    health.ActiveCoordinatorNodeIdentity,
                    health.ActiveFenceToken,
                    health.Topology.Nodes.Select(n => new DashboardClusterNodeItem(
                        n.NodeIdentity,
                        n.Role.ToString(),
                        n.HealthStatus.ToString(),
                        n.UmbracoVersion,
                        n.PackageVersion,
                        n.LastHeartbeatUtc,
                        n.ObservationKind.ToString())).ToArray(),
                    health.CompatibilityWarnings);
            }
            catch
            {
                // Cluster discovery must not break the operator dashboard.
                clusterSummary = null;
            }
        }

        return new DashboardSummary(
            new DashboardEnvironmentSummary(environments.Count, connected, healthy, envItems),
            new DashboardDeploymentSummary(
                active,
                succeeded,
                failed,
                partiallyApplied,
                recoveryRequired,
                verificationMismatch,
                recentDeployments,
                verifiedLast7Days),
            new DashboardApprovalSummary(pendingApprovals, highRisk, stale),
            new DashboardDriftSummary(driftEnvs),
            recentActivity,
            setupIncomplete: setup.IsIncomplete,
            cluster: clusterSummary);
    }
}
