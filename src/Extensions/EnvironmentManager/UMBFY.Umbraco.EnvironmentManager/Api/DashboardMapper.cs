using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Domain.Bootstrap;
using UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dashboard;
using UMBFY.Umbraco.EnvironmentManager.Domain.Diagnostics;
using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;
using UMBFY.Umbraco.EnvironmentManager.Domain.Setup;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

internal static class DashboardMapper
{
    public static DashboardSummaryResponseModel Map(DashboardSummary summary) =>
        new()
        {
            Environments = new DashboardEnvironmentsResponseModel
            {
                Total = summary.Environments.Total,
                Connected = summary.Environments.Connected,
                Healthy = summary.Environments.Healthy,
                Items = summary.Environments.Items.Select(e => new DashboardEnvironmentItemResponseModel
                {
                    Id = e.Id,
                    Name = e.Name,
                    EnvironmentType = e.EnvironmentType,
                    ConnectionStatus = e.ConnectionStatus,
                    VerifiedRemoteIdentity = e.VerifiedRemoteIdentity,
                    LastCheckedUtc = e.LastCheckedUtc,
                    LastSnapshotUtc = e.LastSnapshotUtc,
                    DetectedUmbracoVersion = e.DetectedUmbracoVersion,
                    DetectedPackageVersion = e.DetectedPackageVersion,
                    IsLocalInstance = e.IsLocalInstance,
                    SnapshotItemCount = e.SnapshotItemCount,
                    SnapshotStatus = e.SnapshotStatus,
                    DriftBaselineConfigured = e.DriftBaselineConfigured,
                    DriftStatus = e.DriftStatus,
                    DriftActiveFindings = e.DriftActiveFindings,
                    LastSuccessfulConnectionUtc = e.LastSuccessfulConnectionUtc,
                    ReadinessWarnings = e.ReadinessWarnings.ToArray(),
                }).ToArray(),
            },
            Deployments = new DashboardDeploymentsResponseModel
            {
                Active = summary.Deployments.Active,
                Succeeded = summary.Deployments.Succeeded,
                Failed = summary.Deployments.Failed,
                PartiallyApplied = summary.Deployments.PartiallyApplied,
                RecoveryRequired = summary.Deployments.RecoveryRequired,
                VerificationMismatch = summary.Deployments.VerificationMismatch,
                Recent = summary.Deployments.Recent.Select(d => new DashboardDeploymentItemResponseModel
                {
                    Id = d.Id,
                    PlanId = d.PlanId,
                    SourceEnvironmentId = d.SourceEnvironmentId,
                    TargetEnvironmentId = d.TargetEnvironmentId,
                    Status = d.Status,
                    StartedUtc = d.StartedUtc,
                    CompletedUtc = d.CompletedUtc,
                }).ToArray(),
            },
            Approvals = new DashboardApprovalsResponseModel
            {
                Pending = summary.Approvals.Pending,
                HighRisk = summary.Approvals.HighRisk,
                Stale = summary.Approvals.Stale,
            },
            Drift = new DashboardDriftResponseModel
            {
                EnvironmentsWithActiveFindings = summary.Drift.EnvironmentsWithActiveFindings,
            },
            RecentActivity = summary.RecentActivity.Select(a => new DashboardActivityResponseModel
            {
                Kind = a.Kind,
                Summary = a.Summary,
                OccurredUtc = a.OccurredUtc,
                RelatedId = a.RelatedId,
                EnvironmentId = a.EnvironmentId,
            }).ToArray(),
            SetupIncomplete = summary.SetupIncomplete,
            VerifiedDeploymentsLast7Days = summary.Deployments.VerifiedLast7Days,
            Cluster = summary.Cluster is null
                ? null
                : new DashboardClusterResponseModel
                {
                    LogicalEnvironmentIdentity = summary.Cluster.LogicalEnvironmentIdentity,
                    ClusterMode = summary.Cluster.ClusterMode,
                    TopologyConfidence = summary.Cluster.TopologyConfidence,
                    HostingProvider = summary.Cluster.HostingProvider,
                    NodeCount = summary.Cluster.NodeCount,
                    HealthyNodes = summary.Cluster.HealthyNodes,
                    UnhealthyNodes = summary.Cluster.UnhealthyNodes,
                    PromotionReadiness = summary.Cluster.PromotionReadiness,
                    Convergence = summary.Cluster.Convergence,
                    SchedulingPublisherNodeIdentity = summary.Cluster.SchedulingPublisherNodeIdentity,
                    ActiveCoordinatorNodeIdentity = summary.Cluster.ActiveCoordinatorNodeIdentity,
                    ActiveFenceToken = summary.Cluster.ActiveFenceToken,
                    Nodes = summary.Cluster.Nodes.Select(n => new DashboardClusterNodeResponseModel
                    {
                        NodeIdentity = n.NodeIdentity,
                        Role = n.Role,
                        HealthStatus = n.HealthStatus,
                        UmbracoVersion = n.UmbracoVersion,
                        PackageVersion = n.PackageVersion,
                        LastHeartbeatUtc = n.LastHeartbeatUtc,
                        ObservationKind = n.ObservationKind,
                    }).ToArray(),
                    Warnings = summary.Cluster.Warnings.ToArray(),
                },
        };

    public static PromotionRouteResponseModel Map(PromotionRoute route) =>
        new()
        {
            Id = route.Id,
            SourceEnvironmentId = route.SourceEnvironmentId,
            TargetEnvironmentId = route.TargetEnvironmentId,
            IsEnabled = route.IsEnabled,
            CreatedUtc = route.CreatedUtc,
            CreatedBy = route.CreatedBy,
        };

    public static SetupStateResponseModel Map(SetupState state) =>
        new()
        {
            CompletedSteps = state.CompletedSteps.Select(s => s.ToString()).ToArray(),
            UpdatedUtc = state.UpdatedUtc,
            CompletedUtc = state.CompletedUtc,
            IsIncomplete = state.IsIncomplete,
        };

    public static CredentialMetadataResponseModel Map(CredentialMetadata metadata) =>
        new()
        {
            EnvironmentId = metadata.EnvironmentId,
            CredentialReference = metadata.CredentialReference,
            AuthenticationType = metadata.AuthenticationType.ToString(),
            CreatedUtc = metadata.CreatedUtc,
            LastUsedUtc = metadata.LastUsedUtc,
            Revoked = metadata.Revoked,
            Scopes = metadata.Scopes.ToArray(),
        };

    public static CredentialRotationResponseModel Map(CredentialRotationResult result) =>
        new()
        {
            PlaintextSecret = result.PlaintextSecret,
            CredentialReference = result.CredentialReference,
            Scopes = result.Scopes.ToArray(),
            CreatedUtc = result.CreatedUtc,
        };

    public static EnvironmentDiagnosticsResponseModel Map(EnvironmentDiagnostics diagnostics) =>
        new()
        {
            EnvironmentId = diagnostics.EnvironmentId,
            Connection = Map(diagnostics.Connection),
            Authentication = Map(diagnostics.Authentication),
            Identity = Map(diagnostics.Identity),
            Protocol = Map(diagnostics.Protocol),
            Snapshot = Map(diagnostics.Snapshot),
            Promotion = Map(diagnostics.Promotion),
            Verification = Map(diagnostics.Verification),
            Recovery = Map(diagnostics.Recovery),
            DiscoveredCapabilities = diagnostics.DiscoveredCapabilities.ToArray(),
            LocalCapabilities = diagnostics.LocalCapabilities.ToArray(),
        };

    public static BootstrapPreviewResponseModel Map(BootstrapPreview preview) =>
        new()
        {
            SourceEnvironmentId = preview.SourceEnvironmentId,
            TargetEnvironmentId = preview.TargetEnvironmentId,
            SourceSnapshotId = preview.SourceSnapshotId,
            TargetSnapshotId = preview.TargetSnapshotId,
            SourceItemCountsByKind = preview.SourceItemCountsByKind.ToDictionary(
                k => k.Key.ToString(),
                v => v.Value,
                StringComparer.Ordinal),
            TargetItemCountsByKind = preview.TargetItemCountsByKind.ToDictionary(
                k => k.Key.ToString(),
                v => v.Value,
                StringComparer.Ordinal),
            SourceManagedItemCount = preview.SourceManagedItemCount,
            TargetManagedItemCount = preview.TargetManagedItemCount,
            IsBootstrapCandidate = preview.IsBootstrapCandidate,
            Readiness = preview.Readiness.ToString(),
            UnsupportedRequiredOperations = preview.UnsupportedRequiredOperations.ToArray(),
            BlockingReasons = preview.BlockingReasons.ToArray(),
            Warnings = preview.Warnings.ToArray(),
        };

    private static DiagnosticCheckResponseModel Map(DiagnosticCheck check) =>
        new()
        {
            Available = check.Available,
            Status = check.Status,
            Message = check.Message,
        };
}
