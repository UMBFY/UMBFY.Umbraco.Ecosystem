namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dashboard;

/// <summary>
/// Aggregated operator dashboard. Counts are derived only from registered stores — never fabricated.
/// </summary>
public sealed class DashboardSummary
{
    public DashboardSummary(
        DashboardEnvironmentSummary environments,
        DashboardDeploymentSummary deployments,
        DashboardApprovalSummary approvals,
        DashboardDriftSummary drift,
        IReadOnlyList<DashboardActivityItem> recentActivity,
        bool setupIncomplete,
        DashboardClusterSummary? cluster = null)
    {
        Environments = environments;
        Deployments = deployments;
        Approvals = approvals;
        Drift = drift;
        RecentActivity = (recentActivity ?? Array.Empty<DashboardActivityItem>()).ToArray();
        SetupIncomplete = setupIncomplete;
        Cluster = cluster;
    }

    public DashboardEnvironmentSummary Environments { get; }
    public DashboardDeploymentSummary Deployments { get; }
    public DashboardApprovalSummary Approvals { get; }
    public DashboardDriftSummary Drift { get; }
    public IReadOnlyList<DashboardActivityItem> RecentActivity { get; }
    public bool SetupIncomplete { get; }

    /// <summary>ENV-13 local cluster observation — null when discovery is unavailable.</summary>
    public DashboardClusterSummary? Cluster { get; }
}

public sealed class DashboardClusterSummary
{
    public DashboardClusterSummary(
        string logicalEnvironmentIdentity,
        string clusterMode,
        string topologyConfidence,
        string hostingProvider,
        int nodeCount,
        int healthyNodes,
        int unhealthyNodes,
        string promotionReadiness,
        string convergence,
        string? schedulingPublisherNodeIdentity,
        string? activeCoordinatorNodeIdentity,
        long? activeFenceToken,
        IReadOnlyList<DashboardClusterNodeItem> nodes,
        IReadOnlyList<string> warnings)
    {
        LogicalEnvironmentIdentity = logicalEnvironmentIdentity ?? string.Empty;
        ClusterMode = clusterMode ?? string.Empty;
        TopologyConfidence = topologyConfidence ?? string.Empty;
        HostingProvider = hostingProvider ?? string.Empty;
        NodeCount = nodeCount;
        HealthyNodes = healthyNodes;
        UnhealthyNodes = unhealthyNodes;
        PromotionReadiness = promotionReadiness ?? string.Empty;
        Convergence = convergence ?? string.Empty;
        SchedulingPublisherNodeIdentity = schedulingPublisherNodeIdentity;
        ActiveCoordinatorNodeIdentity = activeCoordinatorNodeIdentity;
        ActiveFenceToken = activeFenceToken;
        Nodes = (nodes ?? Array.Empty<DashboardClusterNodeItem>()).ToArray();
        Warnings = (warnings ?? Array.Empty<string>()).ToArray();
    }

    public string LogicalEnvironmentIdentity { get; }
    public string ClusterMode { get; }
    public string TopologyConfidence { get; }
    public string HostingProvider { get; }
    public int NodeCount { get; }
    public int HealthyNodes { get; }
    public int UnhealthyNodes { get; }
    public string PromotionReadiness { get; }
    public string Convergence { get; }
    public string? SchedulingPublisherNodeIdentity { get; }
    public string? ActiveCoordinatorNodeIdentity { get; }
    public long? ActiveFenceToken { get; }
    public IReadOnlyList<DashboardClusterNodeItem> Nodes { get; }
    public IReadOnlyList<string> Warnings { get; }
}

public sealed class DashboardClusterNodeItem
{
    public DashboardClusterNodeItem(
        string nodeIdentity,
        string role,
        string healthStatus,
        string? umbracoVersion,
        string? packageVersion,
        DateTimeOffset lastHeartbeatUtc,
        string observationKind)
    {
        NodeIdentity = nodeIdentity ?? string.Empty;
        Role = role ?? string.Empty;
        HealthStatus = healthStatus ?? string.Empty;
        UmbracoVersion = umbracoVersion;
        PackageVersion = packageVersion;
        LastHeartbeatUtc = lastHeartbeatUtc;
        ObservationKind = observationKind ?? string.Empty;
    }

    public string NodeIdentity { get; }
    public string Role { get; }
    public string HealthStatus { get; }
    public string? UmbracoVersion { get; }
    public string? PackageVersion { get; }
    public DateTimeOffset LastHeartbeatUtc { get; }
    public string ObservationKind { get; }
}

public sealed class DashboardEnvironmentSummary
{
    public DashboardEnvironmentSummary(
        int total,
        int connected,
        int healthy,
        IReadOnlyList<DashboardEnvironmentItem> items)
    {
        Total = total;
        Connected = connected;
        Healthy = healthy;
        Items = (items ?? Array.Empty<DashboardEnvironmentItem>()).ToArray();
    }

    public int Total { get; }
    public int Connected { get; }
    public int Healthy { get; }
    public IReadOnlyList<DashboardEnvironmentItem> Items { get; }
}

public sealed class DashboardEnvironmentItem
{
    public DashboardEnvironmentItem(
        Guid id,
        string name,
        string environmentType,
        string connectionStatus,
        string? verifiedRemoteIdentity,
        DateTimeOffset? lastCheckedUtc,
        DateTimeOffset? lastSnapshotUtc,
        string? detectedUmbracoVersion = null,
        string? detectedPackageVersion = null,
        bool isLocalInstance = false,
        int? snapshotItemCount = null,
        string? snapshotStatus = null,
        bool driftBaselineConfigured = false,
        string? driftStatus = null,
        int driftActiveFindings = 0,
        DateTimeOffset? lastSuccessfulConnectionUtc = null,
        IReadOnlyList<string>? readinessWarnings = null)
    {
        Id = id;
        Name = name ?? string.Empty;
        EnvironmentType = environmentType ?? string.Empty;
        ConnectionStatus = connectionStatus ?? string.Empty;
        VerifiedRemoteIdentity = verifiedRemoteIdentity;
        LastCheckedUtc = lastCheckedUtc;
        LastSnapshotUtc = lastSnapshotUtc;
        DetectedUmbracoVersion = detectedUmbracoVersion;
        DetectedPackageVersion = detectedPackageVersion;
        IsLocalInstance = isLocalInstance;
        SnapshotItemCount = snapshotItemCount;
        SnapshotStatus = snapshotStatus;
        DriftBaselineConfigured = driftBaselineConfigured;
        DriftStatus = driftStatus;
        DriftActiveFindings = driftActiveFindings;
        LastSuccessfulConnectionUtc = lastSuccessfulConnectionUtc;
        ReadinessWarnings = (readinessWarnings ?? Array.Empty<string>()).ToArray();
    }

    public Guid Id { get; }
    public string Name { get; }
    public string EnvironmentType { get; }
    public string ConnectionStatus { get; }
    public string? VerifiedRemoteIdentity { get; }
    public DateTimeOffset? LastCheckedUtc { get; }
    public DateTimeOffset? LastSnapshotUtc { get; }
    public string? DetectedUmbracoVersion { get; }
    public string? DetectedPackageVersion { get; }
    public bool IsLocalInstance { get; }
    public int? SnapshotItemCount { get; }
    public string? SnapshotStatus { get; }
    public bool DriftBaselineConfigured { get; }
    public string? DriftStatus { get; }
    public int DriftActiveFindings { get; }
    public DateTimeOffset? LastSuccessfulConnectionUtc { get; }
    public IReadOnlyList<string> ReadinessWarnings { get; }
}

public sealed class DashboardDeploymentSummary
{
    public DashboardDeploymentSummary(
        int active,
        int succeeded,
        int failed,
        int partiallyApplied,
        int recoveryRequired,
        int verificationMismatch,
        IReadOnlyList<DashboardDeploymentItem> recent,
        int verifiedLast7Days = 0)
    {
        Active = active;
        Succeeded = succeeded;
        Failed = failed;
        PartiallyApplied = partiallyApplied;
        RecoveryRequired = recoveryRequired;
        VerificationMismatch = verificationMismatch;
        Recent = (recent ?? Array.Empty<DashboardDeploymentItem>()).ToArray();
        VerifiedLast7Days = verifiedLast7Days;
    }

    public int Active { get; }
    public int Succeeded { get; }
    public int Failed { get; }
    public int PartiallyApplied { get; }
    public int RecoveryRequired { get; }
    public int VerificationMismatch { get; }
    public IReadOnlyList<DashboardDeploymentItem> Recent { get; }
    public int VerifiedLast7Days { get; }
}

public sealed class DashboardDeploymentItem
{
    public DashboardDeploymentItem(
        Guid id,
        Guid planId,
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        string status,
        DateTimeOffset startedUtc,
        DateTimeOffset? completedUtc)
    {
        Id = id;
        PlanId = planId;
        SourceEnvironmentId = sourceEnvironmentId;
        TargetEnvironmentId = targetEnvironmentId;
        Status = status ?? string.Empty;
        StartedUtc = startedUtc;
        CompletedUtc = completedUtc;
    }

    public Guid Id { get; }
    public Guid PlanId { get; }
    public Guid SourceEnvironmentId { get; }
    public Guid TargetEnvironmentId { get; }
    public string Status { get; }
    public DateTimeOffset StartedUtc { get; }
    public DateTimeOffset? CompletedUtc { get; }
}

public sealed class DashboardApprovalSummary
{
    public DashboardApprovalSummary(int pending, int highRisk, int stale)
    {
        Pending = pending;
        HighRisk = highRisk;
        Stale = stale;
    }

    public int Pending { get; }
    public int HighRisk { get; }
    public int Stale { get; }
}

public sealed class DashboardDriftSummary
{
    public DashboardDriftSummary(int environmentsWithActiveFindings)
    {
        EnvironmentsWithActiveFindings = environmentsWithActiveFindings;
    }

    public int EnvironmentsWithActiveFindings { get; }
}

public sealed class DashboardActivityItem
{
    public DashboardActivityItem(
        string kind,
        string summary,
        DateTimeOffset occurredUtc,
        Guid? relatedId = null,
        Guid? environmentId = null)
    {
        Kind = kind ?? string.Empty;
        Summary = summary ?? string.Empty;
        OccurredUtc = occurredUtc;
        RelatedId = relatedId;
        EnvironmentId = environmentId;
    }

    public string Kind { get; }
    public string Summary { get; }
    public DateTimeOffset OccurredUtc { get; }
    public Guid? RelatedId { get; }
    public Guid? EnvironmentId { get; }
}
