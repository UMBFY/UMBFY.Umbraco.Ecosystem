namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class DashboardSummaryResponseModel
{
    public required DashboardEnvironmentsResponseModel Environments { get; init; }
    public required DashboardDeploymentsResponseModel Deployments { get; init; }
    public required DashboardApprovalsResponseModel Approvals { get; init; }
    public required DashboardDriftResponseModel Drift { get; init; }
    public required DashboardActivityResponseModel[] RecentActivity { get; init; }
    public required bool SetupIncomplete { get; init; }
    public DashboardClusterResponseModel? Cluster { get; init; }

    /// <summary>Configured logical identity of this Umbraco instance.</summary>
    public string? LocalIdentity { get; init; }

    public string? PackageVersion { get; init; }

    public string? UmbracoVersion { get; init; }

    /// <summary>Verified deployment verifications completed in the last 7 days.</summary>
    public int VerifiedDeploymentsLast7Days { get; init; }
}

public sealed class DashboardClusterResponseModel
{
    public required string LogicalEnvironmentIdentity { get; init; }
    public required string ClusterMode { get; init; }
    public required string TopologyConfidence { get; init; }
    public required string HostingProvider { get; init; }
    public required int NodeCount { get; init; }
    public required int HealthyNodes { get; init; }
    public required int UnhealthyNodes { get; init; }
    public required string PromotionReadiness { get; init; }
    public required string Convergence { get; init; }
    public string? SchedulingPublisherNodeIdentity { get; init; }
    public string? ActiveCoordinatorNodeIdentity { get; init; }
    public long? ActiveFenceToken { get; init; }
    public required DashboardClusterNodeResponseModel[] Nodes { get; init; }
    public required string[] Warnings { get; init; }
}

public sealed class DashboardClusterNodeResponseModel
{
    public required string NodeIdentity { get; init; }
    public required string Role { get; init; }
    public required string HealthStatus { get; init; }
    public string? UmbracoVersion { get; init; }
    public string? PackageVersion { get; init; }
    public required DateTimeOffset LastHeartbeatUtc { get; init; }
    public required string ObservationKind { get; init; }
}

public sealed class DashboardEnvironmentsResponseModel
{
    public required int Total { get; init; }
    public required int Connected { get; init; }
    public required int Healthy { get; init; }
    public required DashboardEnvironmentItemResponseModel[] Items { get; init; }
}

public sealed class DashboardEnvironmentItemResponseModel
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required string EnvironmentType { get; init; }
    public required string ConnectionStatus { get; init; }
    public string? VerifiedRemoteIdentity { get; init; }
    public DateTimeOffset? LastCheckedUtc { get; init; }
    public DateTimeOffset? LastSnapshotUtc { get; init; }
    public string? DetectedUmbracoVersion { get; init; }
    public string? DetectedPackageVersion { get; init; }
    public bool IsLocalInstance { get; init; }
    public int? SnapshotItemCount { get; init; }
    public string? SnapshotStatus { get; init; }
    public bool DriftBaselineConfigured { get; init; }
    public string? DriftStatus { get; init; }
    public int DriftActiveFindings { get; init; }
    public DateTimeOffset? LastSuccessfulConnectionUtc { get; init; }
    public string[] ReadinessWarnings { get; init; } = [];
}

public sealed class DashboardDeploymentsResponseModel
{
    public required int Active { get; init; }
    public required int Succeeded { get; init; }
    public required int Failed { get; init; }
    public required int PartiallyApplied { get; init; }
    public required int RecoveryRequired { get; init; }
    public required int VerificationMismatch { get; init; }
    public required DashboardDeploymentItemResponseModel[] Recent { get; init; }
}

public sealed class DashboardDeploymentItemResponseModel
{
    public required Guid Id { get; init; }
    public required Guid PlanId { get; init; }
    public required Guid SourceEnvironmentId { get; init; }
    public required Guid TargetEnvironmentId { get; init; }
    public required string Status { get; init; }
    public required DateTimeOffset StartedUtc { get; init; }
    public DateTimeOffset? CompletedUtc { get; init; }
}

public sealed class DashboardApprovalsResponseModel
{
    public required int Pending { get; init; }
    public required int HighRisk { get; init; }
    public required int Stale { get; init; }
}

public sealed class DashboardDriftResponseModel
{
    public required int EnvironmentsWithActiveFindings { get; init; }
}

public sealed class DashboardActivityResponseModel
{
    public required string Kind { get; init; }
    public required string Summary { get; init; }
    public required DateTimeOffset OccurredUtc { get; init; }
    public Guid? RelatedId { get; init; }
    public Guid? EnvironmentId { get; init; }
}

public sealed class PromotionRouteResponseModel
{
    public required Guid Id { get; init; }
    public required Guid SourceEnvironmentId { get; init; }
    public required Guid TargetEnvironmentId { get; init; }
    public required bool IsEnabled { get; init; }
    public required DateTimeOffset CreatedUtc { get; init; }
    public string? CreatedBy { get; init; }
}

public sealed class UpsertPromotionRouteRequestModel
{
    public Guid SourceEnvironmentId { get; set; }
    public Guid TargetEnvironmentId { get; set; }
    public bool IsEnabled { get; set; } = true;
}

public sealed class SetupStateResponseModel
{
    public required string[] CompletedSteps { get; init; }
    public required DateTimeOffset UpdatedUtc { get; init; }
    public DateTimeOffset? CompletedUtc { get; init; }
    public required bool IsIncomplete { get; init; }
}

public sealed class SaveSetupStateRequestModel
{
    public string[]? CompletedSteps { get; set; }
}

public sealed class CredentialMetadataResponseModel
{
    public required Guid EnvironmentId { get; init; }
    public required string CredentialReference { get; init; }
    public required string AuthenticationType { get; init; }
    public required DateTimeOffset CreatedUtc { get; init; }
    public DateTimeOffset? LastUsedUtc { get; init; }
    public required bool Revoked { get; init; }
    public required string[] Scopes { get; init; }
}

public sealed class CredentialRotationResponseModel
{
    public required string PlaintextSecret { get; init; }
    public required string CredentialReference { get; init; }
    public required string[] Scopes { get; init; }
    public required DateTimeOffset CreatedUtc { get; init; }
}

public sealed class EnvironmentDiagnosticsResponseModel
{
    public required Guid EnvironmentId { get; init; }
    public required DiagnosticCheckResponseModel Connection { get; init; }
    public required DiagnosticCheckResponseModel Authentication { get; init; }
    public required DiagnosticCheckResponseModel Identity { get; init; }
    public required DiagnosticCheckResponseModel Protocol { get; init; }
    public required DiagnosticCheckResponseModel Snapshot { get; init; }
    public required DiagnosticCheckResponseModel Promotion { get; init; }
    public required DiagnosticCheckResponseModel Verification { get; init; }
    public required DiagnosticCheckResponseModel Recovery { get; init; }
    public required string[] DiscoveredCapabilities { get; init; }
    public required string[] LocalCapabilities { get; init; }
}

public sealed class DiagnosticCheckResponseModel
{
    public required bool Available { get; init; }
    public required string Status { get; init; }
    public string? Message { get; init; }
}

public sealed class BootstrapPairRequestModel
{
    public Guid SourceEnvironmentId { get; set; }
    public Guid TargetEnvironmentId { get; set; }
}

public sealed class BootstrapPreviewResponseModel
{
    public required Guid SourceEnvironmentId { get; init; }
    public required Guid TargetEnvironmentId { get; init; }
    public Guid? SourceSnapshotId { get; init; }
    public Guid? TargetSnapshotId { get; init; }
    public required Dictionary<string, int> SourceItemCountsByKind { get; init; }
    public required Dictionary<string, int> TargetItemCountsByKind { get; init; }
    public required int SourceManagedItemCount { get; init; }
    public required int TargetManagedItemCount { get; init; }
    public required bool IsBootstrapCandidate { get; init; }
    public required string Readiness { get; init; }
    public required string[] UnsupportedRequiredOperations { get; init; }
    public required string[] BlockingReasons { get; init; }
    public required string[] Warnings { get; init; }
}
